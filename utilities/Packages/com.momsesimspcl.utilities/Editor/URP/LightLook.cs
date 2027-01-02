using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MomSesImSpcl.Utilities.URP.Editor
{
    /// <summary>
    /// Lights the open scene from a few lines and renders it next to the way it was before: sun, ambient light, fog, sky and lamps. <br/>
    /// 2D scenes use <see cref="Global2D"/> and <see cref="Lamp2D"/>. Running it again replaces the lamps of the last run. <br/>
    /// Colors are <c>#FF9A4A</c> or, for lamps and the sun, a temperature such as <c>2700K</c>.
    /// </summary>
    /// <remarks>
    /// <b>Undo brings the lamps and the sun back, but not ambient light, fog and sky: save the scene first.</b> <br/>
    /// Performance: an editor tool; call it once per look.
    /// </remarks>
    public sealed class LightLook
    {
        #region Constants
        /// <summary>
        /// A lamp reaches twice as far as the distance it is set for; there URP's soft range limit leaves this share of the light.
        /// </summary>
        private const float RANGE_LOSS = 0.879f;
        #endregion

        #region Fields
        /// <summary>
        /// The camera of both pictures.
        /// </summary>
        private readonly Camera camera;
        /// <summary>
        /// Parent of all lamps of this look.
        /// </summary>
        private readonly Transform root;
        /// <summary>
        /// The scene before this run.
        /// </summary>
        private readonly Texture2D before;
        #endregion

        #region Constructors
        /// <summary>
        /// Takes the first picture, then removes the lamps of the last run.
        /// </summary>
        /// <param name="name">Name of the parent object. Two looks with different names can exist side by side.</param>
        public LightLook(Camera camera, string name = "Light Look")
        {
            this.camera = camera;
            this.before = PostLook.Shoot(camera);
            var _old = GameObject.Find(name);

            if (_old != null)
            {
                Undo.DestroyObjectImmediate(_old);
            }

            this.root = new GameObject(name).transform;
            Undo.RegisterCreatedObjectUndo(this.root.gameObject, name);
        }
        #endregion

        #region Methods
        /// <summary>
        /// All meshes and sprites with this name, for <see cref="Shine"/>. "Lamp" also finds Lamp (1) and Lamp_2, but not LampPole.
        /// </summary>
        public static Renderer[] Parts(string name) => Array.FindAll(UnityEngine.Object.FindObjectsByType<Renderer>(), _Part =>
            _Part.name.StartsWith(name, StringComparison.OrdinalIgnoreCase) && (_Part.name.Length == name.Length || !char.IsLetter(_Part.name[name.Length])));

        /// <summary>
        /// The middle of each of these <see cref="Parts"/>: the places for lamps.
        /// </summary>
        public static Vector3[] Places(string name) => Array.ConvertAll(Parts(name), _Part => _Part.bounds.center);

        /// <summary>
        /// Sun or moon: the Directional Light of the scene, created if there is none.
        /// </summary>
        /// <param name="height">Degrees above the horizon: 10 long shadows, 50 a new scene, 90 straight down.</param>
        /// <param name="direction">Where the light travels: 0 along +Z, 90 along +X. Light from the side shows form, from behind the camera it looks flat.</param>
        /// <param name="intensity">1 shows a white wall that faces the light as white. 0 turns the light off.</param>
        /// <param name="shadow">Darkness of the shadows, 0 to 1.</param>
        public Light Sun(float height, float direction, string color, float intensity, float shadow = 1f)
        {
            var _sun = RenderSettings.sun;

            if (_sun == null)
            {
                foreach (var _light in UnityEngine.Object.FindObjectsByType<Light>())
                {
                    if (_light.type == LightType.Directional)
                    {
                        _sun = _light;
                    }
                }
            }

            if (_sun == null)
            {
                _sun = new GameObject("Sun").AddComponent<Light>();
                _sun.type = LightType.Directional;
                Undo.RegisterCreatedObjectUndo(_sun.gameObject, "Sun");
            }

            Undo.RecordObjects(new UnityEngine.Object[] { _sun, _sun.transform }, "Sun");
            RenderSettings.sun = _sun;
            _sun.enabled = intensity > 0f;
            _sun.transform.rotation = Quaternion.Euler(height, direction, 0f);
            return Set(_sun, color, intensity, shadow);
        }

        /// <summary>
        /// Light without direction, the color of the shadows: from above, from the side and from below.
        /// </summary>
        /// <param name="reflections">Strength of the sky in shiny surfaces. They keep showing the old sky, so lower it for evening and night.</param>
        public void Ambient(string sky, string horizon, string ground, float reflections = 1f)
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = PostLook.Hex(sky);
            RenderSettings.ambientEquatorColor = PostLook.Hex(horizon);
            RenderSettings.ambientGroundColor = PostLook.Hex(ground);
            RenderSettings.reflectionIntensity = reflections;
        }

        /// <summary>
        /// Fog that hides 63 % of a surface at 1 / density meters.
        /// </summary>
        /// <param name="density">Exponential Squared, per meter; 0 turns the fog off.</param>
        /// <param name="fill">Fills the background with the fog color. Fog does not touch a skybox, so in thick fog far objects would stand in front of it like cutouts.</param>
        public void Fog(string color, float density, bool fill = false)
        {
            RenderSettings.fog = density > 0f;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = PostLook.Hex(color);
            RenderSettings.fogDensity = density;
            Undo.RecordObject(this.camera, "Background");
            this.camera.clearFlags = fill ? CameraClearFlags.SolidColor : CameraClearFlags.Skybox;
            this.camera.backgroundColor = PostLook.Hex(color);
        }

        /// <summary>
        /// Unity's procedural sky, which follows the height and color of the sun.
        /// </summary>
        /// <param name="exposure">Brightness: day 1.3, night 0.05 to 0.2.</param>
        /// <param name="air">Atmosphere Thickness: below 1 deep blue to black, above 1 pale, then orange near a low sun.</param>
        public void Sky(float exposure, float air, string tint, string ground)
        {
            var _sky = new Material(Shader.Find("Skybox/Procedural")) { name = "Light Look Sky" };
            _sky.SetFloat("_Exposure", exposure);
            _sky.SetFloat("_AtmosphereThickness", air);
            _sky.SetColor("_SkyTint", PostLook.Hex(tint));
            _sky.SetColor("_GroundColor", PostLook.Hex(ground));
            RenderSettings.skybox = _sky;
        }

        /// <summary>
        /// Point light, set by what it should do instead of by intensity: this much light on a surface this far away.
        /// </summary>
        /// <param name="brightness">1 = as bright as a sun of intensity 1.</param>
        /// <param name="at">Distance in meters from the lamp to the floor, wall or table it is meant for.</param>
        /// <param name="shadow">Darkness of the shadows; 0 casts none. A Point light needs six shadow maps, a <see cref="Spot"/> one.</param>
        public Light Lamp(string name, Vector3 position, string color, float brightness, float at, float shadow = 0f)
        {
            var _light = new GameObject(name).AddComponent<Light>();
            _light.type = LightType.Point;
            _light.transform.SetParent(this.root, false);
            _light.transform.position = position;
            _light.range = at * 2f;
            return Set(_light, color, brightness * at * at / RANGE_LOSS, shadow);
        }

        /// <summary>
        /// Spot light with this much light at its target.
        /// </summary>
        /// <param name="angle">Full cone in degrees. The pool on the floor is 2 x distance x tan(angle / 2) wide.</param>
        /// <param name="edge">Share of the cone that is evenly bright: 0.4 soft pool, 0.95 hard theatre edge.</param>
        public Light Spot(string name, Vector3 position, Vector3 target, string color, float brightness, float angle, float shadow = 1f, float edge = 0.4f)
        {
            var _aim = target - position;
            var _light = this.Lamp(name, position, color, brightness, _aim.magnitude, shadow);
            _light.type = LightType.Spot;
            _light.spotAngle = angle;
            _light.innerSpotAngle = angle * edge;
            _light.transform.rotation = Quaternion.LookRotation(_aim, Mathf.Abs(_aim.normalized.y) > 0.99f ? Vector3.forward : Vector3.up);
            return _light;
        }

        /// <summary>
        /// Glowing rectangle for a window or a ceiling panel: soft light without any cost in the game, but it exists only in the bake of <see cref="Bounce"/>.
        /// </summary>
        /// <param name="target">Point it faces.</param>
        /// <param name="intensity">Moonlit window 0.5, ceiling panel 34: the smaller the rectangle, the more.</param>
        /// <param name="size">Width and height in meters.</param>
        public Light Area(string name, Vector3 position, Vector3 target, string color, float intensity, Vector2 size)
        {
            var _light = this.Spot(name, position, target, color, 1f, 90f);
            _light.type = LightType.Rectangle;
            _light.intensity = intensity;
            _light.areaSize = size;
            _light.range = 30f;
            _light.lightmapBakeType = LightmapBakeType.Baked;
            return _light;
        }

        /// <summary>
        /// 2D scenes: the light every sprite gets, 1 = the colors of the sprite. Without it every layer that no lamp reaches is black.
        /// </summary>
        /// <param name="layers">Sorting layers it lights; none = all. A second call with "Characters" gives these a brighter light than the room.</param>
        public Light2D Global2D(string color, float intensity, params string[] layers)
        {
            var _own = layers.Length == 0 ? Array.ConvertAll(SortingLayer.layers, _Layer => _Layer.id) : Array.ConvertAll(layers, SortingLayer.NameToID);

            foreach (var _other in UnityEngine.Object.FindObjectsByType<Light2D>())
            {
                if (_other.lightType != Light2D.LightType.Global)
                {
                    continue;
                }

                Undo.RecordObject(_other, "Layers");
                _other.targetSortingLayers = Array.FindAll(_other.targetSortingLayers, _Id => Array.IndexOf(_own, _Id) < 0);
            }

            var _light = this.Set2D("Global Light 2D", Vector2.zero, Light2D.LightType.Global, color, intensity);
            _light.targetSortingLayers = _own;
            return _light;
        }

        /// <summary>
        /// 2D scenes: a round lamp. Walls and crates block it when they have a Shadow Caster 2D.
        /// </summary>
        /// <param name="intensity">Added to the global light: 1 to 1.5 for a torch.</param>
        /// <param name="radius">Units until the light ends.</param>
        /// <param name="shadow">Darkness of the shadows; 0 casts none.</param>
        /// <param name="falloff">0 is bright up to the edge, 1 fades early.</param>
        public Light2D Lamp2D(string name, Vector2 position, string color, float intensity, float radius, float shadow = 0.9f, float falloff = 0.6f)
        {
            var _light = this.Set2D(name, position, Light2D.LightType.Point, color, intensity);
            _light.pointLightInnerRadius = 0f;
            _light.pointLightOuterRadius = radius;
            _light.falloffIntensity = falloff;
            _light.shadowsEnabled = shadow > 0f;
            _light.shadowIntensity = shadow;
            var _normals = new SerializedObject(_light);
            _normals.FindProperty("m_NormalMapQuality").intValue = (int)Light2D.NormalMapQuality.Fast;
            _normals.FindProperty("m_NormalMapDistance").floatValue = radius / 3f; // height of the lamp: too low, and it only grazes the floor
            _normals.ApplyModifiedPropertiesWithoutUndo();
            return _light;
        }

        /// <summary>
        /// Light through leaves, blinds or a window: a pattern in front of a light (a cookie). Not for Point lights.
        /// </summary>
        /// <param name="pattern">Share of the light that passes at x, y; both run from 0 to 1.</param>
        /// <param name="meters">Size of the pattern under the sun, where it repeats. A Spot light shows it once, as wide as its cone.</param>
        public static void Cookie(Light light, Func<float, float, float> pattern, float meters = 5f)
        {
            const int _size = 256;
            var _pixels = new Color[_size * _size];

            for (var _i = 0; _i < _pixels.Length; _i++)
            {
                _pixels[_i] = Color.white * Mathf.Clamp01(pattern((_i % _size + 0.5f) / _size, (_i / _size + 0.5f) / _size));
            }

            var _cookie = new Texture2D(_size, _size, TextureFormat.RGBA32, true, true)
            {
                name = light.name + " Cookie",
                wrapMode = light.type == LightType.Directional ? TextureWrapMode.Mirror : TextureWrapMode.Clamp,
            };
            _cookie.SetPixels(_pixels);
            _cookie.Apply();
            light.cookie = _cookie;
            light.GetUniversalAdditionalLightData().lightCookieSize = Vector2.one * meters;
        }

        /// <summary>
        /// Makes lamp glass, flames, windows and signs look lit. It lights nothing around them: that is the job of a lamp next to it.
        /// </summary>
        /// <param name="strength">Above the bloom threshold it glows. Above about 4 the color burns out to white.</param>
        public void Shine(string color, float strength, params Renderer[] parts)
        {
            foreach (var _part in parts)
            {
                Undo.RecordObject(_part, "Shine");
                _part.shadowCastingMode = ShadowCastingMode.Off; // else the glass blocks the lamp inside it
                var _lit = new Material(_part.sharedMaterial);
#if UNITY_6000_7_OR_NEWER
                _lit.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmission;
#else
                _lit.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
#endif
                _lit.EnableKeyword("_EMISSION");
                _lit.SetColor("_EmissionColor", PostLook.Hex(color).linear * strength);
                _part.sharedMaterial = _lit;
            }
        }

        /// <summary>
        /// Bakes the light that floor and walls throw back, and a reflection of the room for metal and glass. Call it after the last lamp. Walls, floor and furniture must be Static and the scene saved; people and movable things get their light from probes. It sets every lamp of the scene except <see cref="Area"/> to Mixed and replaces the lighting settings and the existing bake of the scene. Undo does not bring them back.
        /// </summary>
        /// <param name="room">Inside of the room.</param>
        /// <param name="strength">1 = as in reality, up to 1.5 for a friendlier room. More looks flat: use brighter lamps instead.</param>
        /// <returns>The number of lightmaps, or what is missing.</returns>
        public string Bounce(Bounds room, float strength = 1.2f)
        {
            if (string.IsNullOrEmpty(EditorSceneManager.GetActiveScene().path))
            {
                return "Not baked: save the scene first";
            }

            var _still = Array.FindAll(UnityEngine.Object.FindObjectsByType<MeshRenderer>(), _Part =>
                (GameObjectUtility.GetStaticEditorFlags(_Part.gameObject) & StaticEditorFlags.ContributeGI) != 0 && _Part.TryGetComponent(out MeshFilter _filter) && _filter.sharedMesh != null);

            if (_still.Length == 0)
            {
                return "Not baked: set walls, floor and furniture to Static";
            }

            foreach (var _part in _still)
            {
                _part.receiveGI = _part.bounds.size.magnitude > 1f && _part.GetComponent<MeshFilter>().sharedMesh.HasVertexAttribute(VertexAttribute.TexCoord1) ? ReceiveGI.Lightmaps : ReceiveGI.LightProbes;
            }

            foreach (var _lamp in UnityEngine.Object.FindObjectsByType<Light>())
            {
                if (_lamp.type != LightType.Rectangle)
                {
                    _lamp.lightmapBakeType = LightmapBakeType.Mixed;
                }
            }

            var _points = new List<Vector3>();

            for (var _x = room.min.x + 0.3f; _x < room.max.x; _x += 1.2f)
            {
                for (var _z = room.min.z + 0.3f; _z < room.max.z; _z += 1.2f)
                {
                    for (var _y = room.min.y + 0.2f; _y < room.max.y; _y += 0.8f)
                    {
                        _points.Add(new Vector3(_x, _y, _z));
                    }
                }
            }

            this.Child("Light Probes").AddComponent<LightProbeGroup>().probePositions = _points.ToArray();

            var _mirror = this.Child("Reflection").AddComponent<ReflectionProbe>();
            _mirror.transform.position = room.center;
            _mirror.size = room.size + Vector3.one * 0.4f;
            _mirror.blendDistance = 0f; // the default fades into the sky over the last meter: a blue floor and blue shelves at night
            _mirror.boxProjection = true;

#pragma warning disable CS0618 // obsolete in 6000.7, but a project can still have it on
            Lightmapping.lightingSettings = new LightingSettings
            {
                name = "Room", bakedGI = true, realtimeGI = false, mixedBakeMode = MixedLightingMode.IndirectOnly, directionalityMode = LightmapsMode.NonDirectional,
                lightmapper = LightingSettings.Lightmapper.UnityComputeGPU, lightmapResolution = 24f, lightmapMaxSize = 1024, indirectSampleCount = 256, maxBounces = 4, indirectScale = strength,
            };
#pragma warning restore CS0618

            if (!Lightmapping.Bake())
            {
                return "The bake failed: see the console";
            }

            var _boxes = UniversalRenderPipeline.asset != null && UniversalRenderPipeline.asset.reflectionProbeBoxProjection;
            return LightmapSettings.lightmaps.Length + " lightmaps" + (_boxes ? "" : ". Reflections are shifted: switch on Box Projection in the URP Asset (Lighting > Reflection Probes)");
        }

        /// <summary>
        /// A new object of this look.
        /// </summary>
        private GameObject Child(string _Name)
        {
            var _child = new GameObject(_Name);
            _child.transform.SetParent(this.root, false);
            return _child;
        }

        /// <summary>
        /// Renders the scene and writes it (right) next to the picture from before this run (left). Look at the picture before calling the light done.
        /// </summary>
        /// <param name="path">For example Logs/light.png. Not below Temp, which Unity deletes on exit.</param>
        /// <returns>Brightness of both pictures and every project setting that hides a part of the light.</returns>
        public string Save(string path)
        {
            var _report = PostLook.Compare(this.before, PostLook.Shoot(this.camera), path);
            var _pipeline = UniversalRenderPipeline.asset;
            var _shadows = Array.Exists(this.root.GetComponentsInChildren<Light>(), _Lamp => _Lamp.shadows != LightShadows.None);

            if (_shadows && !_pipeline.supportsAdditionalLightShadows)
            {
                _report += "\nLamps cast no shadows: turn on Lighting > Additional Lights > Cast Shadows in " + _pipeline.name;
            }

            var _flat = this.root.GetComponentInChildren<Light2D>() != null;

            if (_flat && !(_pipeline.rendererDataList[0] is Renderer2DData))
            {
                _report += "\n2D lights do nothing: the first renderer of " + _pipeline.name + " must be a 2D Renderer";
            }

            if (!_flat && !_pipeline.supportsSoftShadows)
            {
                _report += "\nShadows have hard, stepped edges: turn on Shadows > Soft Shadows in " + _pipeline.name;
            }

            if (!_pipeline.supportsHDR)
            {
                _report += "\nBright lamps are cut off and do not glow: turn on Quality > HDR in " + _pipeline.name;
            }

            if (!this.camera.GetUniversalAdditionalCameraData().renderPostProcessing)
            {
                _report += "\nNo tone mapping and no glow: turn on Rendering > Post Processing on the camera";
            }

            return _report;
        }

        /// <summary>
        /// Sets what sun and lamps have in common.
        /// </summary>
        private static Light Set(Light _Light, string _Color, float _Intensity, float _Shadow)
        {
            var _kelvin = _Color.EndsWith("K", StringComparison.Ordinal);
            _Light.useColorTemperature = _kelvin;

            if (_kelvin)
            {
                _Light.colorTemperature = float.Parse(_Color.Substring(0, _Color.Length - 1), CultureInfo.InvariantCulture);
            }

            _Light.color = _kelvin ? Color.white : PostLook.Hex(_Color);
            _Light.intensity = _Intensity;
            _Light.shadows = _Shadow > 0f ? LightShadows.Soft : LightShadows.None;
            _Light.shadowStrength = _Shadow;
            _Light.cookie = null;
            return _Light;
        }

        /// <summary>
        /// Creates a 2D light. Its color is a linear value, so a picked color is converted.
        /// </summary>
        private Light2D Set2D(string _Name, Vector2 _Position, Light2D.LightType _Type, string _Color, float _Intensity)
        {
            var _light = new GameObject(_Name).AddComponent<Light2D>();
            _light.transform.SetParent(this.root, false);
            _light.transform.position = _Position;
            _light.lightType = _Type;
            _light.color = PostLook.Hex(_Color).linear;
            _light.intensity = _Intensity;
            return _light;
        }
        #endregion
    }
}
