#if MOMSESIMSPCL_PARTICLESYSTEM && MOMSESIMSPCL_IMAGECONVERSION
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace MomSesImSpcl.Utilities.Editor
{
    /// <summary>
    /// Renders a Particle System prefab at several points in time, so an effect can be judged by eye without Play mode. <br/>
    /// <i>Effects that need their own scripts or the VFX Graph must be captured in Play mode. Needs <c>com.unity.modules.particlesystem</c> and <c>com.unity.modules.imageconversion</c>.</i>
    /// </summary>
    /// <remarks>
    /// Performance: an editor tool that takes seconds; call it once per look.
    /// </remarks>
    public static class EffectCapture
    {
        #region Constants
        /// <summary>
        /// Width and height of one picture in the sheet, in pixels.
        /// </summary>
        private const int CELL = 256;
        /// <summary>
        /// Half of the camera's vertical field of view, in degrees.
        /// </summary>
        private const float HALF_FOV = 15f;
        #endregion

        #region Fields
        /// <summary>
        /// Backdrop that shows glow and soft edges.
        /// </summary>
        private static readonly Color dark = new Color(0.04f, 0.045f, 0.06f);
        /// <summary>
        /// Backdrop on which additive layers wash out.
        /// </summary>
        private static readonly Color bright = new Color(0.75f, 0.78f, 0.8f);
        /// <summary>
        /// View from the front, slightly from above.
        /// </summary>
        private static readonly Vector3 front = new Vector3(0f, -0.2f, 1f).normalized;
        /// <summary>
        /// View from the side; shows layers that lie in the wrong plane.
        /// </summary>
        private static readonly Vector3 side = new Vector3(-1f, -0.2f, 0f).normalized;
        #endregion

        #region Methods
        /// <summary>
        /// Batch mode entry: <c>-executeMethod MomSesImSpcl.Utilities.Editor.EffectCapture.Run -effect Assets/Fx.prefab [-scene Assets/A.unity] [-out Logs/effect.png] [-times 0.1,0.5,1] [-radius 2]</c>. <br/>
        /// <b>Do not pass <c>-nographics</c>.</b>
        /// </summary>
        public static void Run()
        {
            var _args = Environment.GetCommandLineArgs();

            string Arg(string _Name, string _Fallback)
            {
                var _i = Array.IndexOf(_args, _Name);
                return _i >= 0 && _i + 1 < _args.Length ? _args[_i + 1] : _Fallback;
            }

            float Number(string _Text) => float.Parse(_Text, CultureInfo.InvariantCulture);

            var _scene = Arg("-scene", null);

            if (_scene != null)
            {
                EditorSceneManager.OpenScene(_scene);
            }

            var _times = Arg("-times", "0.1,0.5,1,2,4").Split(',').Select(Number).ToArray();
            Debug.Log(Capture(Arg("-effect", null), Arg("-out", "Logs/effect.png"), _times, Vector3.zero, Number(Arg("-radius", "0"))));
        }

        /// <summary>
        /// Writes two sheets, one column per time. The first has the rows front on dark, front on bright and side on dark. The second, with "_layers" added to its name, has one row per layer, in the order of the returned report.
        /// </summary>
        /// <param name="prefabPath">Asset path of the effect prefab.</param>
        /// <param name="outPath">Path of the first PNG.</param>
        /// <param name="times">Seconds after the start, one per column.</param>
        /// <param name="position">Where the effect stands in the open scene.</param>
        /// <param name="radius">Radius in meters to frame around the effect, or 0 to fit everything it draws.</param>
        /// <returns>Particles and changed pixels per layer and time. A layer with particles but no pixels is marked INVISIBLE.</returns>
        public static string Capture(string prefabPath, string outPath, float[] times, Vector3 position = default, float radius = 0f)
        {
            var _prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);

            if (!_prefab)
            {
                throw new FileNotFoundException("No prefab at " + prefabPath);
            }

            var _asyncShaders = ShaderUtil.allowAsyncCompilation;
            var _effect = Object.Instantiate(_prefab, position, _prefab.transform.rotation);
            // The scene's own camera brings the project's post-processing with it.
            var _rig = Camera.main ? Object.Instantiate(Camera.main.gameObject) : new GameObject("Capture", typeof(Camera));
            _effect.hideFlags = _rig.hideFlags = HideFlags.DontSave;
            // URP gives its color buffer the format of this target: an 8-bit one would cut brightness above 1 before bloom and tone mapping.
            var _target = RenderTexture.GetTemporary(CELL, CELL, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);

            try
            {
                ShaderUtil.allowAsyncCompilation = false; // otherwise the first pictures show placeholder shaders
                var _systems = _effect.GetComponentsInChildren<ParticleSystem>();
                var _roots = _systems.Where(_S => !_S.transform.parent || !_S.transform.parent.GetComponentInParent<ParticleSystem>()).ToArray();
                var _renderers = _effect.GetComponentsInChildren<Renderer>().Where(_R => _R.enabled).ToArray();

                if (_renderers.Length == 0)
                {
                    throw new ArgumentException("Nothing to draw: no active Renderer in " + prefabPath, nameof(prefabPath));
                }

                foreach (var _root in _roots)
                {
                    _root.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }

                for (var _i = 0; _i < _systems.Length; _i++)
                {
                    if (!_systems[_i].useAutoRandomSeed)
                    {
                        continue;
                    }

                    _systems[_i].useAutoRandomSeed = false; // the same particles in every picture
                    _systems[_i].randomSeed = (uint)_i + 1;
                }

                void Seek(float _Time)
                {
                    foreach (var _root in _roots)
                    {
                        _root.Simulate(_Time, true, true, true);
                    }

                    // Simulate fills sub-emitter children but leaves them undrawn and without bounds; writing the particles back repairs both.
                    foreach (var _child in _systems.Except(_roots))
                    {
                        var _particles = new ParticleSystem.Particle[_child.particleCount];
                        _child.GetParticles(_particles);
                        _child.SetParticles(_particles);
                    }
                }

                var _bounds = new Bounds(position, Vector3.one * 0.1f);

                foreach (var _time in times)
                {
                    Seek(_time);

                    foreach (var _r in _renderers)
                    {
                        if (!_r.TryGetComponent(out ParticleSystem _ps) || _ps.particleCount > 0)
                        {
                            _bounds.Encapsulate(_r.bounds);
                        }
                    }
                }

                var _frame = radius > 0f ? radius : _bounds.extents.magnitude;
                var _camera = _rig.GetComponent<Camera>();
                var _center = radius > 0f ? position + Vector3.up * (radius * 0.5f) : _bounds.center;

                Color32[] Shoot(Vector3 _Direction, Color _Backdrop)
                {
                    var _distance = _frame / Mathf.Tan(HALF_FOV * Mathf.Deg2Rad);
                    _rig.transform.SetPositionAndRotation(_center - _Direction * _distance, Quaternion.LookRotation(_Direction));
                    _camera.clearFlags = CameraClearFlags.SolidColor;
                    _camera.backgroundColor = _Backdrop;
                    _camera.orthographic = false;
                    _camera.fieldOfView = HALF_FOV * 2f;
                    _camera.nearClipPlane = _distance * 0.05f;
                    _camera.farClipPlane = _distance * 4f;
                    return Render(_camera, _target);
                }

                void Show(bool _Visible)
                {
                    foreach (var _r in _renderers)
                    {
                        _r.enabled = _Visible;
                    }
                }

                // Renderer bounds are far larger than what is drawn, so zoom in on the pixels that change.
                for (var _pass = 0; _pass < 2 && radius <= 0f; _pass++)
                {
                    Vector2 _min = Vector2.one * CELL, _max = Vector2.zero;
                    Show(false);
                    var _empty = Shoot(front, dark);
                    Show(true);

                    foreach (var _time in times)
                    {
                        Seek(_time);
                        var _picture = Shoot(front, dark);

                        for (var _i = 0; _i < _picture.Length; _i++)
                        {
                            if (!Differs(_picture[_i], _empty[_i]))
                            {
                                continue;
                            }

                            var _pixel = new Vector2(_i % CELL, _i / CELL);
                            _min = Vector2.Min(_min, _pixel);
                            _max = Vector2.Max(_max, _pixel + Vector2.one);
                        }
                    }

                    if (_min.x > _max.x)
                    {
                        break; // nothing visible at any time
                    }

                    var _middle = (_min + _max) / CELL - Vector2.one;
                    _center += (_rig.transform.right * _middle.x + _rig.transform.up * _middle.y) * _frame;
                    _frame *= Mathf.Max(_max.x - _min.x, _max.y - _min.y) / CELL * 1.1f;
                }

                var _sheet = new Texture2D(CELL * times.Length, CELL * 3, TextureFormat.RGBA32, false);
                var _layers = new Texture2D(CELL * times.Length, CELL * _renderers.Length, TextureFormat.RGBA32, false);
                var _report = new StringBuilder($"{prefabPath}: framed radius {_frame:F2} m\n");

                for (var _column = 0; _column < times.Length; _column++)
                {
                    Seek(times[_column]);
                    Paste(_sheet, Shoot(front, dark), _column, 0);
                    Paste(_sheet, Shoot(front, bright), _column, 1);
                    Paste(_sheet, Shoot(side, dark), _column, 2);

                    Show(false);
                    var _empty = Shoot(front, dark);

                    for (var _row = 0; _row < _renderers.Length; _row++)
                    {
                        _renderers[_row].enabled = true;
                        var _alone = Shoot(front, dark);
                        _renderers[_row].enabled = false;
                        Paste(_layers, _alone, _column, _row);

                        var _pixels = 0;

                        for (var _i = 0; _i < _alone.Length; _i++)
                        {
                            if (Differs(_alone[_i], _empty[_i]))
                            {
                                _pixels++;
                            }
                        }

                        var _count = _renderers[_row].TryGetComponent(out ParticleSystem _ps) ? _ps.particleCount : 1;
                        _report.AppendLine($"t={times[_column]:F2} {_renderers[_row].name}: {_count} particles, {_pixels} pixels{(_count > 0 && _pixels == 0 ? " INVISIBLE" : "")}");
                    }

                    Show(true);
                }

                Save(_sheet, outPath);
                Save(_layers, Path.ChangeExtension(outPath, null) + "_layers.png");
                return _report.ToString();
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation = _asyncShaders;
                RenderTexture.ReleaseTemporary(_target);
                Object.DestroyImmediate(_effect);
                Object.DestroyImmediate(_rig);
            }
        }

        /// <summary>
        /// Renders one picture with the active render pipeline and reads it back.
        /// </summary>
        private static Color32[] Render(Camera _Camera, RenderTexture _Target)
        {
            var _request = new RenderPipeline.StandardRequest { destination = _Target };

            if (RenderPipeline.SupportsRenderRequest(_Camera, _request))
            {
                RenderPipeline.SubmitRenderRequest(_Camera, _request);
            }
            else
            {
                _Camera.targetTexture = _Target;
                _Camera.Render();
                _Camera.targetTexture = null;
            }

            var _previous = RenderTexture.active;
            var _shown = RenderTexture.GetTemporary(CELL, CELL, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(_Target, _shown);
            RenderTexture.active = _shown;
            var _picture = new Texture2D(CELL, CELL, TextureFormat.RGBA32, false);
            _picture.ReadPixels(new Rect(0, 0, CELL, CELL), 0, 0);
            RenderTexture.active = _previous;
            RenderTexture.ReleaseTemporary(_shown);
            var _pixels = _picture.GetPixels32();
            Object.DestroyImmediate(_picture);

            for (var _i = 0; _i < _pixels.Length; _i++)
            {
                _pixels[_i].a = 255; // additive layers leave alpha behind
            }

            return _pixels;
        }

        /// <summary>
        /// Whether an eye could tell two pixels apart.
        /// </summary>
        private static bool Differs(Color32 _A, Color32 _B) => Math.Abs(_A.r - _B.r) + Math.Abs(_A.g - _B.g) + Math.Abs(_A.b - _B.b) > 6;

        /// <summary>
        /// Copies one picture into a sheet; row 0 is at the top.
        /// </summary>
        private static void Paste(Texture2D _Sheet, Color32[] _Pixels, int _Column, int _Row) =>
            _Sheet.SetPixels32(_Column * CELL, _Sheet.height - (_Row + 1) * CELL, CELL, CELL, _Pixels);

        /// <summary>
        /// Writes a sheet as PNG and frees it.
        /// </summary>
        private static void Save(Texture2D _Sheet, string _Path)
        {
            var _folder = Path.GetDirectoryName(_Path);

            if (!string.IsNullOrEmpty(_folder))
            {
                Directory.CreateDirectory(_folder);
            }

            File.WriteAllBytes(_Path, _Sheet.EncodeToPNG());
            Object.DestroyImmediate(_Sheet);
        }
        #endregion
    }
}
#endif
