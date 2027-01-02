using System;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MomSesImSpcl.Utilities.URP.Editor
{
    /// <summary>
    /// Builds a look (grading, glow, lens effects, scene light) as a saved Volume Profile and renders it next to the scene without it. <br/>
    /// <i>Running it again with the same path updates the profile.</i>
    /// </summary>
    /// <remarks>
    /// Performance: an editor tool; call it once per look.
    /// </remarks>
    public sealed class PostLook
    {
        #region Fields
        /// <summary>
        /// The profile asset that holds the look.
        /// </summary>
        private readonly VolumeProfile profile;
        /// <summary>
        /// Color that replaces the skybox, or null to leave the camera's background alone.
        /// </summary>
        private Color? fill;
        #endregion

        #region Constructors
        /// <summary>
        /// Opens or creates the profile.
        /// </summary>
        /// <param name="assetPath">Path below Assets: builds keep only effects that a profile there uses.</param>
        public PostLook(string assetPath)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(assetPath));
            this.profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(assetPath);

            if (this.profile == null)
            {
                this.profile = VolumeProfileFactory.CreateVolumeProfileAtPath(assetPath);
            }

            foreach (var _component in this.profile.components)
            {
                _component.SetAllOverridesTo(false);
            }
        }
        #endregion

        #region Methods
        /// <summary>
        /// Tonemapping, White Balance and Color Adjustments. Exposure in stops, the others from -100 to 100.
        /// </summary>
        public void Tone(TonemappingMode mode, float exposure, float temperature, float tint, float contrast, float saturation)
        {
            this.Get<Tonemapping>().mode.Override(mode);
            var _balance = this.Get<WhiteBalance>();
            _balance.temperature.Override(temperature);
            _balance.tint.Override(tint);
            var _color = this.Get<ColorAdjustments>();
            _color.postExposure.Override(exposure);
            _color.contrast.Override(contrast);
            _color.saturation.Override(saturation);
        }

        /// <summary>
        /// Channel Mixer: each output channel as percent of the red, green and blue input. Neutral: 100 on its own channel.
        /// </summary>
        public void Mixer((float r, float g, float b) red, (float r, float g, float b) green, (float r, float g, float b) blue)
        {
            var _mixer = this.Get<ChannelMixer>();
            _mixer.redOutRedIn.Override(red.r);
            _mixer.redOutGreenIn.Override(red.g);
            _mixer.redOutBlueIn.Override(red.b);
            _mixer.greenOutRedIn.Override(green.r);
            _mixer.greenOutGreenIn.Override(green.g);
            _mixer.greenOutBlueIn.Override(green.b);
            _mixer.blueOutRedIn.Override(blue.r);
            _mixer.blueOutGreenIn.Override(blue.g);
            _mixer.blueOutBlueIn.Override(blue.b);
        }

        /// <summary>
        /// Split Toning. #808080 is neutral; the balance from -100 to 100 moves the border between both.
        /// </summary>
        public void Split(string shadows, string highlights, float balance = 0f)
        {
            var _split = this.Get<SplitToning>();
            _split.shadows.Override(Hex(shadows));
            _split.highlights.Override(Hex(highlights));
            _split.balance.Override(balance);
        }

        /// <summary>
        /// Shadows Midtones Highlights. #FFFFFF is neutral, the last value lifts or lowers the brightness.
        /// </summary>
        public void Regions((string color, float light) shadows, (string color, float light) midtones, (string color, float light) highlights)
        {
            var _regions = this.Get<ShadowsMidtonesHighlights>();
            _regions.shadows.Override(Wheel(shadows));
            _regions.midtones.Override(Wheel(midtones));
            _regions.highlights.Override(Wheel(highlights));
        }

        /// <summary>
        /// Color Curves, Hue vs Hue. Hues: 0 red, .08 orange, .17 yellow, .33 green, .5 cyan, .61 sky, .83 magenta; value .5 = unchanged.
        /// </summary>
        public void ShiftHues(params (float hue, float value)[] keys) => this.Get<ColorCurves>().hueVsHue.Override(Curve(keys));

        /// <summary>
        /// Color Curves, Hue vs Sat. Same hues; value 0 = gray, .5 = unchanged, 1 = double.
        /// </summary>
        public void SaturateHues(params (float hue, float value)[] keys) => this.Get<ColorCurves>().hueVsSat.Override(Curve(keys));

        /// <summary>
        /// Bloom. The tint gives the glow its color where the light itself burns out to white.
        /// </summary>
        public void Glow(float threshold, float intensity, float scatter, string tint)
        {
            var _bloom = this.Get<Bloom>();
            _bloom.threshold.Override(threshold);
            _bloom.intensity.Override(intensity);
            _bloom.scatter.Override(scatter);
            _bloom.tint.Override(Hex(tint));
        }

        /// <summary>
        /// Vignette. A light above 1 brightens the corners instead of darkening them.
        /// </summary>
        public void Edges(float intensity, float smoothness, string color = "#000000", float light = 1f)
        {
            var _vignette = this.Get<Vignette>();
            _vignette.intensity.Override(intensity);
            _vignette.smoothness.Override(smoothness);
            _vignette.color.Override(Hex(color) * light);
        }

        /// <summary>
        /// Film Grain. A higher response removes the grain from bright areas.
        /// </summary>
        public void Grain(FilmGrainLookup type, float intensity, float response)
        {
            var _grain = this.Get<FilmGrain>();
            _grain.type.Override(type);
            _grain.intensity.Override(intensity);
            _grain.response.Override(response);
        }

        /// <summary>
        /// Chromatic Aberration.
        /// </summary>
        public void Fringes(float intensity) => this.Get<ChromaticAberration>().intensity.Override(intensity);

        /// <summary>
        /// Bokeh Depth of Field. More blur: lower aperture, longer focal length, nearer focus. Perspective cameras only.
        /// </summary>
        public void Focus(float distance, float focalLength, float aperture)
        {
            var _focus = this.Get<DepthOfField>();
            _focus.mode.Override(DepthOfFieldMode.Bokeh);
            _focus.focusDistance.Override(distance);
            _focus.focalLength.Override(focalLength);
            _focus.aperture.Override(aperture);
        }

        /// <summary>
        /// Changes the light of the open scene: main light, flat ambient light, fog and the exposure of the skybox. Leave it out when the light must stay as it is; the grade alone then gives a weaker version of the look.
        /// </summary>
        /// <param name="density">Density of the Exponential Squared fog per meter; 0 turns the fog off.</param>
        /// <param name="sky">Factor on the skybox exposure; works on a copy of the material. 0 = <see cref="Apply"/> fills the camera's background with the fog color: for thick fog, water and storms. Scene fog does not touch a skybox, so far towers would stand in front of it like cutouts. Undo, or the camera's Background Type, brings the skybox back.</param>
        public void Scene(string sun, float intensity, string ambient, string fog, float density, float sky = 1f)
        {
            if (RenderSettings.sun != null)
            {
                Undo.RecordObject(RenderSettings.sun, "Look light");
                RenderSettings.sun.color = Hex(sun);
                RenderSettings.sun.intensity = intensity;
            }

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Hex(ambient);
            RenderSettings.fog = density > 0f;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = Hex(fog);
            RenderSettings.fogDensity = density;
            this.fill = sky == 0f ? Hex(fog) : null;

            if (sky == 0f || RenderSettings.skybox == null || !RenderSettings.skybox.HasFloat("_Exposure"))
            {
                return;
            }

            // The copy remembers the first exposure, or every further run would multiply the factor again.
            var _first = RenderSettings.skybox.GetTag("LookSky", false, string.Empty);

            if (sky == 1f && _first.Length == 0)
            {
                return;
            }

            var _exposure = _first.Length == 0 ? RenderSettings.skybox.GetFloat("_Exposure") : float.Parse(_first, CultureInfo.InvariantCulture);
            var _copy = new Material(RenderSettings.skybox);
            _copy.SetOverrideTag("LookSky", _exposure.ToString("R", CultureInfo.InvariantCulture));
            _copy.SetFloat("_Exposure", _exposure * sky);
            RenderSettings.skybox = _copy;
        }

        /// <summary>
        /// Saves the profile and shows it through a global Volume on the Default layer. Turns on post-processing for the camera and High Dynamic Range grading in the active URP Asset, without which the grade works on clipped colors.
        /// </summary>
        /// <returns>The Volume that shows the look.</returns>
        public Volume Apply(Camera camera, float priority = 10f)
        {
            foreach (var _component in this.profile.components)
            {
                EditorUtility.SetDirty(_component);
            }

            EditorUtility.SetDirty(this.profile);

            var _pipeline = UniversalRenderPipeline.asset;
            _pipeline.supportsHDR = true;
            _pipeline.colorGradingMode = ColorGradingMode.HighDynamicRange;
            EditorUtility.SetDirty(_pipeline);
            AssetDatabase.SaveAssets();

            var _data = camera.GetUniversalAdditionalCameraData();
            _data.renderPostProcessing = true;
            _data.dithering = true;

            if (this.fill.HasValue)
            {
                Undo.RecordObject(camera, "Look sky");
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = this.fill.Value;
            }

            _data.volumeLayerMask |= 1;

            var _owner = GameObject.Find("Look Volume");

            if (_owner == null)
            {
                _owner = new GameObject("Look Volume", typeof(Volume));
            }

            var _volume = _owner.GetComponent<Volume>();
            _volume.isGlobal = true;
            _volume.priority = priority;
            _volume.sharedProfile = this.profile;
            return _volume;
        }

        /// <summary>
        /// Renders the camera without the look (left) and with it (right) into one PNG. Look at the picture before calling the look done.
        /// </summary>
        /// <param name="path">For example Logs/look.png. Not below Temp, which Unity deletes on exit.</param>
        /// <returns>Mean brightness and the share of nearly black and nearly white pixels, before and after.</returns>
        public static string Capture(Camera camera, Volume volume, string path, int width = 1280, int height = 720)
        {
            volume.enabled = false;
            var _before = Shoot(camera, width, height);
            volume.enabled = true;
            return Compare(_before, Shoot(camera, width, height), path);
        }

        /// <summary>
        /// Renders the camera into a new texture, as the player sees it.
        /// </summary>
        public static Texture2D Shoot(Camera camera, int width = 1280, int height = 720)
        {
            // URP gives its color buffer the format of the target: an 8-bit target would cut off everything above 1 before bloom.
            var _target = new RenderTexture(width, height, 32, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
            var _shown = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var _picture = new Texture2D(width, height, TextureFormat.RGB24, false);
            RenderTexture _oldTarget = camera.targetTexture, _oldActive = RenderTexture.active;
            var _request = new RenderPipeline.StandardRequest { destination = _target };

            // The first of the two frames settles the Volume stack.
            for (var _i = 0; _i < 2; _i++)
            {
                RenderPipeline.SubmitRenderRequest(camera, _request);
            }

            Graphics.Blit(_target, _shown);
            RenderTexture.active = _shown;
            _picture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            camera.targetTexture = _oldTarget;
            RenderTexture.active = _oldActive;
            UnityEngine.Object.DestroyImmediate(_target);
            UnityEngine.Object.DestroyImmediate(_shown);
            return _picture;
        }

        /// <summary>
        /// Writes two pictures of the same size side by side into one PNG and destroys them.
        /// </summary>
        /// <returns>Mean brightness and the share of nearly black and nearly white pixels, before and after.</returns>
        public static string Compare(Texture2D before, Texture2D after, string path)
        {
            int _width = before.width, _height = before.height;
            var _sheet = new Texture2D(_width * 2, _height, TextureFormat.RGB24, false);
            var _report = path;

            for (var _side = 0; _side < 2; _side++)
            {
                var _pixels = (_side == 0 ? before : after).GetPixels();
                _sheet.SetPixels(_width * _side, 0, _width, _height, _pixels);
                float _sum = 0f, _black = 0f, _white = 0f;

                foreach (var _pixel in _pixels)
                {
                    var _light = _pixel.grayscale;
                    _sum += _light;

                    if (_light < 0.03f)
                    {
                        _black++;
                    }

                    if (_light > 0.98f)
                    {
                        _white++;
                    }
                }

                var _percent = 100f / _pixels.Length;
                _report += $"\n{(_side == 0 ? "without" : "with")}: brightness {_sum * _percent:F0} %, nearly black {_black * _percent:F1} %, nearly white {_white * _percent:F1} %";
            }

            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            File.WriteAllBytes(path, _sheet.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(_sheet);
            UnityEngine.Object.DestroyImmediate(before);
            UnityEngine.Object.DestroyImmediate(after);
            return _report;
        }

        /// <summary>
        /// Finds an override in the profile or adds it as part of the asset.
        /// </summary>
        private T Get<T>() where T : VolumeComponent =>
            this.profile.TryGet(out T _component) ? _component : VolumeProfileFactory.CreateVolumeComponent<T>(this.profile, false, false);

        /// <summary>
        /// Converts a trackball setting: color plus brightness offset.
        /// </summary>
        private static Vector4 Wheel((string color, float light) _Value)
        {
            var _color = Hex(_Value.color);
            return new Vector4(_color.r, _color.g, _color.b, _Value.light);
        }

        /// <summary>
        /// Builds a looping hue curve.
        /// </summary>
        private static TextureCurve Curve((float hue, float value)[] _Keys) =>
            new TextureCurve(Array.ConvertAll(_Keys, _Key => new Keyframe(_Key.hue, _Key.value)), 0.5f, true, new Vector2(0f, 1f));

        /// <summary>
        /// Reads a color.
        /// </summary>
        /// <param name="_Text">For example #FF8800.</param>
        /// <returns>The color.</returns>
        /// <exception cref="ArgumentException">When the text is not a color.</exception>
        internal static Color Hex(string _Text) =>
            ColorUtility.TryParseHtmlString(_Text, out var _color) ? _color : throw new ArgumentException("Not a color: " + _Text);
        #endregion
    }
}
