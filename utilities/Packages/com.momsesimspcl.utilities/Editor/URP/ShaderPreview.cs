#if MOMSESIMSPCL_UGUI
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace MomSesImSpcl.Utilities.URP.Editor
{
    /// <summary>
    /// Renders a material or shader on a test shape at several times and angles, on dark, mid and bright background, into one contact sheet, and writes its compile messages beside it: so a shader can be judged without building a scene. <br/>
    /// Menu: Assets > Render Shader Preview. <br/>
    /// Command line: <c>-batchmode -executeMethod MomSesImSpcl.Utilities.URP.Editor.ShaderPreview.RenderFromCommandLine -material Assets/Water.mat</c>, optional <c>-shape Sphere -out C:/sheet.png -times 0,0.5,1 -yaws 0,35 -property _Dissolve</c>. <br/>
    /// <b>Do not pass <c>-nographics</c>.</b>
    /// </summary>
    /// <remarks>
    /// Performance: an editor tool that takes seconds; call it once per look.
    /// </remarks>
    public static class ShaderPreview
    {
        #region Types
        /// <summary>
        /// The object that the material is rendered on.
        /// </summary>
        public enum Shape
        {
            /// <summary>
            /// Chosen from the shader: uGUI, sprite, quad for shaders with a plane preview, otherwise a sphere.
            /// </summary>
            Auto,

            /// <summary>
            /// A square of 1 x 1 unit.
            /// </summary>
            Quad,

            /// <summary>
            /// A sphere with a diameter of 1 unit.
            /// </summary>
            Sphere,

            /// <summary>
            /// A cube of 1 unit, tilted so that its top is visible.
            /// </summary>
            Cube,

            /// <summary>
            /// A quad in the proportions of a playing card, 63 : 88, with a height of 1 unit.
            /// </summary>
            Card,

            /// <summary>
            /// A RawImage of 200 x 200 UI units on a world space Canvas.
            /// </summary>
            UguiImage,

            /// <summary>
            /// A SpriteRenderer with the texture of the material, or with a test sprite if there is none.
            /// </summary>
            Sprite
        }

        /// <summary>
        /// What to render and where to write it. Every value has a usable default.
        /// </summary>
        public sealed class Settings
        {
            #region Properties
            /// <summary>
            /// The object that the material is rendered on.
            /// </summary>
            public Shape Shape { get; set; }
            /// <summary>
            /// Path of the PNG, absolute or relative to the project; empty for <c>Logs/ShaderPreview/(name).png</c>.
            /// </summary>
            public string OutputPath { get; set; }
            /// <summary>
            /// Values of <c>_Time.y</c> in seconds, one group of columns each.
            /// </summary>
            public float[] Times { get; set; } = { 0f, 0.7f, 1.4f };
            /// <summary>
            /// Turns of the object around its vertical axis in degrees, one column per time each.
            /// </summary>
            public float[] Yaws { get; set; } = { 0f, 35f };
            /// <summary>
            /// Name of a float property that gets the values of <see cref="Times"/> too, for example a progress.
            /// </summary>
            public string TimeProperty { get; set; }
            #endregion
        }

        /// <summary>
        /// A preview scene with camera, light and one object. It is separate from all open scenes.
        /// </summary>
        private sealed class Stage : IDisposable
        {
            #region Constants
            /// <summary>
            /// Distance from the camera to the object in units.
            /// </summary>
            private const float CAMERA_DISTANCE = 3.2f;
            /// <summary>
            /// Side of the Canvas in UI units.
            /// </summary>
            private const float CANVAS_SIZE = 200f;
            /// <summary>
            /// Width of a playing card divided by its height.
            /// </summary>
            private const float CARD_ASPECT = 63f / 88f;
            /// <summary>
            /// Side of one cubemap face in pixels; gives the 7 mipmaps that URP uses for roughness.
            /// </summary>
            private const int ENVIRONMENT_SIZE = 64;
            /// <summary>
            /// Side of the test sprite in pixels.
            /// </summary>
            private const int TEST_SPRITE_SIZE = 64;
            #endregion

            #region Fields
            /// <summary>
            /// Ambient light and reflection from above.
            /// </summary>
            private static readonly Color sky = new Color(0.55f, 0.66f, 0.82f);
            /// <summary>
            /// Ambient light and reflection from below.
            /// </summary>
            private static readonly Color ground = new Color(0.24f, 0.22f, 0.20f);
            /// <summary>
            /// The preview scene, closed in <see cref="Dispose"/>.
            /// </summary>
            private readonly Scene scene;
            /// <summary>
            /// Everything that <see cref="Dispose"/> has to destroy.
            /// </summary>
            private readonly List<Object> owned = new List<Object>();
            /// <summary>
            /// Set the shader time of a cell. <br/>
            /// <i>Several, because URP writes <c>_Time</c> at the start of a camera and again after the shadow maps.</i>
            /// </summary>
            private readonly TimePass[] timePasses =
            {
                new TimePass(RenderPassEvent.BeforeRenderingShadows),
                new TimePass(RenderPassEvent.AfterRenderingShadows),
                new TimePass(RenderPassEvent.BeforeRenderingOpaques)
            };
            /// <summary>
            /// The camera that renders the cells.
            /// </summary>
            private Camera camera;
            /// <summary>
            /// The object that shows the material.
            /// </summary>
            private Transform subject;
            /// <summary>
            /// The material to render.
            /// </summary>
            private Material material;
            /// <summary>
            /// Receives one rendered cell.
            /// </summary>
            private RenderTexture cell;
            /// <summary>
            /// Tilt of <see cref="subject"/> in degrees.
            /// </summary>
            private float pitch;
            #endregion

            #region Constructors
            /// <summary>
            /// Opens the preview scene and directs <see cref="RenderSettings"/> to it.
            /// </summary>
            public Stage()
            {
                this.scene = EditorSceneManager.NewPreviewScene();
                Unsupported.SetOverrideLightingSettings(this.scene);
                RenderPipelineManager.beginCameraRendering += this.OnBeginCameraRendering;
            }
            #endregion

            #region Methods
            /// <summary>
            /// Destroys everything and closes the preview scene.
            /// </summary>
            public void Dispose()
            {
                RenderPipelineManager.beginCameraRendering -= this.OnBeginCameraRendering;
                Unsupported.RestoreOverrideLightingSettings();

                foreach (var _owned in this.owned)
                {
                    Object.DestroyImmediate(_owned);
                }

                EditorSceneManager.ClosePreviewScene(this.scene);
            }

            /// <summary>
            /// Creates everything that the sheet shows.
            /// </summary>
            /// <param name="_Material">The material to render. The stage changes its time property.</param>
            /// <param name="_Shape">The object to create, not <see cref="Shape.Auto"/>.</param>
            public void Build(Material _Material, Shape _Shape)
            {
                this.material = _Material;
                // URP gives its color buffer the format of this texture: with ARGB32, light above 1 is lost before tone mapping.
                this.cell = this.Own(new RenderTexture(CELL_SIZE, CELL_SIZE, 32, RenderTextureFormat.ARGBHalf)
                {
                    antiAliasing = 4
                });
                this.subject = this.CreateSubject(_Shape);
                this.pitch = _Shape == Shape.Cube ? -20f : 0f;
                this.CreateLighting();
                // UI and sprites are usually drawn without tone mapping; it would shift their colors.
                this.CreateCamera(_Shape != Shape.UguiImage && _Shape != Shape.Sprite);
            }

            /// <summary>
            /// Renders all cells.
            /// </summary>
            /// <param name="_Settings">Times and angles to render.</param>
            /// <returns>The sheet as PNG data.</returns>
            public byte[] RenderSheet(Settings _Settings)
            {
                var _rows = backgrounds.Length;
                var _columns = _Settings.Times.Length * _Settings.Yaws.Length;
                var _sheet = this.Own(new Texture2D(_columns * CELL_SIZE, _rows * CELL_SIZE, TextureFormat.RGB24, false));
                var _timeProperty = string.IsNullOrEmpty(_Settings.TimeProperty) ? 0 : Shader.PropertyToID(_Settings.TimeProperty);

                // Not copied: whatever URP and the Canvas create at the first use of a camera exists from the second request on.
                this.RenderCell();

                for (var _cell = 0; _cell < _rows * _columns; _cell++)
                {
                    var _row = _cell / _columns;
                    var _column = _cell % _columns;
                    var _time = _Settings.Times[_column / _Settings.Yaws.Length];

                    if (_timeProperty != 0)
                    {
                        this.material.SetFloat(_timeProperty, _time);
                    }

                    foreach (var _pass in this.timePasses)
                    {
                        _pass.Seconds = _time;
                    }

                    this.subject.rotation = Quaternion.Euler(this.pitch, _Settings.Yaws[_column % _Settings.Yaws.Length], 0f);
                    this.camera.backgroundColor = backgrounds[_row];
                    this.RenderCell();
                    this.CopyCell(_sheet, _column * CELL_SIZE, (_rows - 1 - _row) * CELL_SIZE);
                }

                return _sheet.EncodeToPNG();
            }

            /// <summary>
            /// Renders the current state into <see cref="cell"/>.
            /// </summary>
            private void RenderCell()
            {
                Canvas.ForceUpdateCanvases();
                RenderPipeline.SubmitRenderRequest(this.camera, new RenderPipeline.StandardRequest { destination = this.cell });
            }

            /// <summary>
            /// Copies <see cref="cell"/> into the sheet.
            /// </summary>
            /// <param name="_Sheet">The texture that receives the pixels.</param>
            /// <param name="_X">Left edge of the target area in pixels.</param>
            /// <param name="_Y">Lower edge of the target area in pixels.</param>
            private void CopyCell(Texture2D _Sheet, int _X, int _Y)
            {
                var _previous = RenderTexture.active;
                var _display = RenderTexture.GetTemporary(CELL_SIZE, CELL_SIZE, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                Graphics.Blit(this.cell, _display);
                RenderTexture.active = _display;
                _Sheet.ReadPixels(new Rect(0f, 0f, CELL_SIZE, CELL_SIZE), _X, _Y, false);
                RenderTexture.active = _previous;
                RenderTexture.ReleaseTemporary(_display);
            }

            /// <summary>
            /// Adds <see cref="timePasses"/> to the renderer of <see cref="camera"/>.
            /// </summary>
            /// <param name="_Context">Not used.</param>
            /// <param name="_Camera">The camera that URP is about to render.</param>
            private void OnBeginCameraRendering(ScriptableRenderContext _Context, Camera _Camera)
            {
                if (_Camera != this.camera)
                {
                    return;
                }

                var _renderer = _Camera.GetUniversalAdditionalCameraData().scriptableRenderer;

                foreach (var _pass in this.timePasses)
                {
                    _renderer.EnqueuePass(_pass);
                }
            }

            /// <summary>
            /// Creates the camera with depth and opaque texture.
            /// </summary>
            /// <param name="_HasToneMapping">True to add neutral tone mapping, false to show colors unchanged.</param>
            private void CreateCamera(bool _HasToneMapping)
            {
                this.camera = this.CreateObject<Camera>("Camera");
                // Rendered on request only, never by the Game view.
                this.camera.enabled = false;
                this.camera.scene = this.scene;
                this.camera.clearFlags = CameraClearFlags.SolidColor;
                this.camera.fieldOfView = 30f;
                this.camera.nearClipPlane = 0.1f;
                this.camera.farClipPlane = 20f;
                this.camera.transform.position = new Vector3(0f, 0f, -CAMERA_DISTANCE);

                var _cameraData = this.camera.GetUniversalAdditionalCameraData();
                _cameraData.requiresDepthOption = CameraOverrideOption.On;
                _cameraData.requiresColorOption = CameraOverrideOption.On;
                _cameraData.renderPostProcessing = _HasToneMapping;

                var _profile = this.Own(ScriptableObject.CreateInstance<VolumeProfile>());
                this.Own(_profile.Add<Tonemapping>(true)).mode.value = TonemappingMode.Neutral;
                var _volume = this.CreateObject<Volume>("Volume");
                _volume.isGlobal = true;
                _volume.priority = 1000f;
                _volume.sharedProfile = _profile;
            }

            /// <summary>
            /// Creates sun, fill light, ambient light and reflection, independent of the project and the open scene.
            /// </summary>
            private void CreateLighting()
            {
                var _sun = this.CreateObject<Light>("Sun");
                _sun.type = LightType.Directional;
                _sun.intensity = 1.3f;
                _sun.shadows = LightShadows.Soft;
                _sun.transform.rotation = Quaternion.Euler(40f, 30f, 0f);

                // Shows whether the shader handles additional lights.
                var _fill = this.CreateObject<Light>("Blue light");
                _fill.type = LightType.Point;
                _fill.color = new Color(0.4f, 0.6f, 1f);
                _fill.intensity = 3f;
                _fill.range = 6f;
                _fill.transform.position = new Vector3(1.8f, -0.4f, -1.2f);

                var _ambient = new SphericalHarmonicsL2();
                _ambient.AddAmbientLight(ground);
                _ambient.AddDirectionalLight(Vector3.up, sky - ground, 1f);
                RenderSettings.sun = _sun;
                RenderSettings.ambientMode = AmbientMode.Custom;
                RenderSettings.ambientProbe = _ambient;
                RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
                RenderSettings.customReflectionTexture = this.CreateEnvironment();
            }

            /// <summary>
            /// Creates a cubemap with sky, horizon and ground, so that metal has something to reflect.
            /// </summary>
            /// <returns>The cubemap with mipmaps for rough surfaces.</returns>
            private Cubemap CreateEnvironment()
            {
                var _cubemap = this.Own(new Cubemap(ENVIRONMENT_SIZE, TextureFormat.RGBAHalf, true));
                var _pixels = new Color[ENVIRONMENT_SIZE * ENVIRONMENT_SIZE];

                for (var _face = 0; _face < 6; _face++)
                {
                    for (var _i = 0; _i < _pixels.Length; _i++)
                    {
                        var _u = 2f * (_i % ENVIRONMENT_SIZE + 0.5f) / ENVIRONMENT_SIZE - 1f;
                        var _v = 1f - 2f * (_i / ENVIRONMENT_SIZE + 0.5f) / ENVIRONMENT_SIZE;
                        var _up = (CubemapFace)_face switch
                        {
                            CubemapFace.PositiveY => 1f,
                            CubemapFace.NegativeY => -1f,
                            _ => _v
                        };
                        var _height = _up / Mathf.Sqrt(1f + _u * _u + _v * _v);
                        _pixels[_i] = Color.Lerp(ground, sky, Mathf.SmoothStep(0f, 1f, 0.5f + 4f * _height)) * (1f + Mathf.Max(0f, _height));
                    }

                    _cubemap.SetPixels(_pixels, (CubemapFace)_face);
                }

                _cubemap.Apply(true);
                return _cubemap;
            }

            /// <summary>
            /// Creates the object that shows the material.
            /// </summary>
            /// <param name="_Shape">The object to create, not <see cref="Shape.Auto"/>.</param>
            /// <returns>The transform that the sheet turns.</returns>
            private Transform CreateSubject(Shape _Shape)
            {
                switch (_Shape)
                {
                    case Shape.Quad:
                        return this.CreateMesh("Quad.fbx", Vector3.one);
                    case Shape.Card:
                        return this.CreateMesh("Quad.fbx", new Vector3(CARD_ASPECT, 1f, 1f));
                    case Shape.Sphere:
                        return this.CreateMesh("New-Sphere.fbx", Vector3.one);
                    case Shape.Cube:
                        return this.CreateMesh("Cube.fbx", Vector3.one);
                    case Shape.UguiImage:
                        return this.CreateUguiImage();
                    case Shape.Sprite:
                        return this.CreateSprite();
                    default:
                        throw new ArgumentOutOfRangeException(nameof(_Shape), _Shape, "Unknown shape.");
                }
            }

            /// <summary>
            /// Creates an object with one of the meshes that ship with Unity.
            /// </summary>
            /// <param name="_BuiltinMesh">Resource name of the mesh.</param>
            /// <param name="_Scale">Size of the object.</param>
            /// <returns>The transform that the sheet turns.</returns>
            private Transform CreateMesh(string _BuiltinMesh, Vector3 _Scale)
            {
                var _renderer = this.CreateObject<MeshRenderer>("Mesh");
                _renderer.gameObject.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>(_BuiltinMesh);
                _renderer.sharedMaterial = this.material;
                _renderer.transform.localScale = _Scale;
                return _renderer.transform;
            }

            /// <summary>
            /// Creates a world space Canvas that is an image itself.
            /// </summary>
            /// <returns>The transform that the sheet turns.</returns>
            private Transform CreateUguiImage()
            {
                var _canvas = this.CreateObject<Canvas>("Canvas");
                _canvas.renderMode = RenderMode.WorldSpace;
                var _rect = (RectTransform)_canvas.transform;
                _rect.sizeDelta = new Vector2(CANVAS_SIZE, CANVAS_SIZE);
                _rect.localScale = Vector3.one / CANVAS_SIZE;

                var _image = _canvas.gameObject.AddComponent<RawImage>();
                _image.texture = this.FindMainTexture();
                _image.material = this.material;
                return _rect;
            }

            /// <summary>
            /// Creates a sprite that is 1 unit large on its longer side.
            /// </summary>
            /// <returns>The transform that the sheet turns.</returns>
            private Transform CreateSprite()
            {
                var _texture = this.FindMainTexture();

                if (_texture == null)
                {
                    _texture = this.CreateTestTexture();
                }

                var _area = new Rect(0f, 0f, _texture.width, _texture.height);
                float _pixelsPerUnit = Mathf.Max(_texture.width, _texture.height);
                var _renderer = this.CreateObject<SpriteRenderer>("Sprite");
                _renderer.sprite = this.Own(Sprite.Create(_texture, _area, new Vector2(0.5f, 0.5f), _pixelsPerUnit, 0, SpriteMeshType.FullRect));
                _renderer.sharedMaterial = this.material;
                return _renderer.transform;
            }

            /// <summary>
            /// Reads the texture that the user assigned to the material.
            /// </summary>
            /// <returns>The texture, or <see langword="null"/> if there is none.</returns>
            private Texture2D FindMainTexture() =>
                this.material.HasTexture("_MainTex") ? this.material.GetTexture("_MainTex") as Texture2D : null;

            /// <summary>
            /// Creates a two-colored disc with a transparent margin, so that outlines and edges have room.
            /// </summary>
            /// <returns>The texture, white on the left and orange on the right.</returns>
            private Texture2D CreateTestTexture()
            {
                var _texture = this.Own(new Texture2D(TEST_SPRITE_SIZE, TEST_SPRITE_SIZE, TextureFormat.RGBA32, false));
                var _center = new Vector2(0.5f, 0.5f) * (TEST_SPRITE_SIZE - 1);

                for (var _i = 0; _i < TEST_SPRITE_SIZE * TEST_SPRITE_SIZE; _i++)
                {
                    var _x = _i % TEST_SPRITE_SIZE;
                    var _y = _i / TEST_SPRITE_SIZE;
                    var _color = _x < TEST_SPRITE_SIZE / 2 ? new Color(0.95f, 0.95f, 0.9f) : new Color(0.9f, 0.45f, 0.15f);
                    _color.a = Mathf.Clamp01(0.38f * TEST_SPRITE_SIZE - Vector2.Distance(_center, new Vector2(_x, _y)));
                    _texture.SetPixel(_x, _y, _color);
                }

                _texture.Apply();
                return _texture;
            }

            /// <summary>
            /// Creates an object in the preview scene.
            /// </summary>
            /// <param name="_Name">Name of the object.</param>
            /// <typeparam name="T">The component to add.</typeparam>
            /// <returns>The added component.</returns>
            private T CreateObject<T>(string _Name) where T : Component
            {
                // Hidden from the start, so that the open scene is not marked as changed.
                var _created = EditorUtility.CreateGameObjectWithHideFlags(_Name, HideFlags.HideAndDontSave, typeof(T));
                SceneManager.MoveGameObjectToScene(_created, this.scene);
                this.owned.Add(_created);
                return _created.GetComponent<T>();
            }

            /// <summary>
            /// Registers an object that is not a <see cref="GameObject"/> for <see cref="Dispose"/>.
            /// </summary>
            /// <param name="_Created">The object to destroy later.</param>
            /// <typeparam name="T">Type of the object.</typeparam>
            /// <returns>The same object.</returns>
            private T Own<T>(T _Created) where T : Object
            {
                _Created.hideFlags = HideFlags.HideAndDontSave;
                this.owned.Add(_Created);
                return _Created;
            }
            #endregion
        }

        /// <summary>
        /// Replaces the time that URP gives to all shaders.
        /// </summary>
        private sealed class TimePass : ScriptableRenderPass
        {
            #region Types
            /// <summary>
            /// Carries the time from recording to execution.
            /// </summary>
            private sealed class PassData
            {
                #region Properties
                /// <summary>
                /// The value of <c>_Time.y</c>.
                /// </summary>
                public float Seconds { get; set; }
                #endregion
            }
            #endregion

            #region Fields
            /// <summary>
            /// Id of <c>_Time</c>.
            /// </summary>
            private static readonly int timeId = Shader.PropertyToID("_Time");
            /// <summary>
            /// Id of <c>_SinTime</c>.
            /// </summary>
            private static readonly int sinTimeId = Shader.PropertyToID("_SinTime");
            /// <summary>
            /// Id of <c>_CosTime</c>.
            /// </summary>
            private static readonly int cosTimeId = Shader.PropertyToID("_CosTime");
            /// <summary>
            /// Id of <c>_TimeParameters</c>.
            /// </summary>
            private static readonly int timeParametersId = Shader.PropertyToID("_TimeParameters");
            #endregion

            #region Properties
            /// <summary>
            /// The value of <c>_Time.y</c>.
            /// </summary>
            public float Seconds { get; set; }
            #endregion

            #region Constructors
            /// <summary>
            /// Creates the pass.
            /// </summary>
            /// <param name="_PassEvent">When URP runs the pass.</param>
            public TimePass(RenderPassEvent _PassEvent)
            {
                base.renderPassEvent = _PassEvent;
            }
            #endregion

            #region Methods
            /// <inheritdoc/>
            public override void RecordRenderGraph(RenderGraph _RenderGraph, ContextContainer _FrameData)
            {
                using var _builder = _RenderGraph.AddUnsafePass("Set preview time", out PassData _data);
                _data.Seconds = this.Seconds;
                _builder.AllowPassCulling(false);
                _builder.AllowGlobalStateModification(true);
                _builder.SetRenderFunc(static (PassData _PassData, UnsafeGraphContext _Context) =>
                {
                    var _t = _PassData.Seconds;
                    _Context.cmd.SetGlobalVector(timeId, new Vector4(_t / 20f, _t, _t * 2f, _t * 3f));
                    _Context.cmd.SetGlobalVector(sinTimeId, new Vector4(Mathf.Sin(_t / 8f), Mathf.Sin(_t / 4f), Mathf.Sin(_t / 2f), Mathf.Sin(_t)));
                    _Context.cmd.SetGlobalVector(cosTimeId, new Vector4(Mathf.Cos(_t / 8f), Mathf.Cos(_t / 4f), Mathf.Cos(_t / 2f), Mathf.Cos(_t)));
                    _Context.cmd.SetGlobalVector(timeParametersId, new Vector4(_t, Mathf.Sin(_t), Mathf.Cos(_t), 0f));
                });
            }
            #endregion
        }
        #endregion

        #region Constants
        /// <summary>
        /// Path of the menu item.
        /// </summary>
        private const string MENU_PATH = "Assets/Render Shader Preview";
        /// <summary>
        /// Folder of the sheets without an own output path, relative to the project.
        /// </summary>
        private const string DEFAULT_FOLDER = "Logs/ShaderPreview";
        /// <summary>
        /// Width and height of one cell in pixels.
        /// </summary>
        private const int CELL_SIZE = 256;
        #endregion

        #region Fields
        /// <summary>
        /// Backgrounds of the rows from top to bottom. <br/>
        /// <i>Halos, dark fringes and wrong alpha show on one of them, rarely on all.</i>
        /// </summary>
        private static readonly Color[] backgrounds =
        {
            new Color(0.05f, 0.05f, 0.07f), new Color(0.45f, 0.45f, 0.45f), new Color(0.92f, 0.92f, 0.90f)
        };
        #endregion

        #region Methods
        /// <summary>
        /// Renders the contact sheet and writes a text file with the same name next to it. <br/>
        /// Leaves no object, asset or scene change behind; the given material is copied, not changed.
        /// </summary>
        /// <param name="_MaterialOrShader">A material, or a shader that is rendered with its default values.</param>
        /// <param name="_Settings">What to render; <see langword="null"/> for the defaults.</param>
        /// <returns>True if the shader compiled without errors and the sheet was written, false otherwise.</returns>
        public static bool Render(Object _MaterialOrShader, Settings _Settings = null)
        {
            _Settings ??= new Settings();
            var _source = _MaterialOrShader as Material;
            var _shader = _source != null ? _source.shader : _MaterialOrShader as Shader;
            var _problem = FindProblem(_shader, _Settings);

            if (_problem != null)
            {
                Debug.LogError("ShaderPreview: " + _problem);
                return false;
            }

            var _imagePath = Path.GetFullPath(string.IsNullOrEmpty(_Settings.OutputPath)
                ? $"{DEFAULT_FOLDER}/{Path.GetFileName(_MaterialOrShader.name)}.png"
                : _Settings.OutputPath);
            Directory.CreateDirectory(Path.GetDirectoryName(_imagePath));
            // Otherwise the sheet of an earlier run would look like the result of a shader that no longer compiles.
            File.Delete(_imagePath);

            var _wasAsync = ShaderUtil.allowAsyncCompilation;
            var _material = _source != null ? new Material(_source) : new Material(_shader);
            _material.hideFlags = HideFlags.HideAndDontSave;

            try
            {
                // Asynchronous compilation would put cyan placeholders into the sheet.
                ShaderUtil.allowAsyncCompilation = false;
                var _shape = _Settings.Shape == Shape.Auto ? GuessShape(_material) : _Settings.Shape;

                if (Compile(_material))
                {
                    using var _stage = new Stage();
                    _stage.Build(_material, _shape);
                    File.WriteAllBytes(_imagePath, _stage.RenderSheet(_Settings));
                }

                return WriteReport(_shader, _shape, _imagePath, _Settings);
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation = _wasAsync;
                Object.DestroyImmediate(_material);
            }
        }

        /// <summary>
        /// Entry point for <c>-executeMethod</c>. In batch mode it ends the Editor with exit code 0 or 1.
        /// </summary>
        public static void RenderFromCommandLine()
        {
            var _settings = new Settings
            {
                Shape = Enum.Parse<Shape>(FindArgument("-shape") ?? nameof(Shape.Auto), true),
                OutputPath = FindArgument("-out"),
                TimeProperty = FindArgument("-property")
            };
            _settings.Times = ParseNumbers(FindArgument("-times")) ?? _settings.Times;
            _settings.Yaws = ParseNumbers(FindArgument("-yaws")) ?? _settings.Yaws;

            var _target = FindArgument("-material") ?? string.Empty;
            var _asset = AssetDatabase.LoadAssetAtPath<Object>(_target);
            var _succeeded = Render(_asset != null ? _asset : Shader.Find(_target), _settings);

            if (Application.isBatchMode)
            {
                EditorApplication.Exit(_succeeded ? 0 : 1);
            }
        }

        /// <summary>
        /// Renders the selected material or shader with the default settings and shows the sheet in the file browser.
        /// </summary>
        [MenuItem(MENU_PATH)]
        private static void RenderSelection()
        {
            if (Render(Selection.activeObject))
            {
                EditorUtility.RevealInFinder($"{DEFAULT_FOLDER}/{Path.GetFileName(Selection.activeObject.name)}.png");
            }
        }

        /// <summary>
        /// Enables the menu item for materials and shaders.
        /// </summary>
        /// <returns>True if a material or a shader is selected, false otherwise.</returns>
        [MenuItem(MENU_PATH, true)]
        private static bool CanRenderSelection() => Selection.activeObject is Material || Selection.activeObject is Shader;

        /// <summary>
        /// Checks everything that would make the sheet empty or misleading.
        /// </summary>
        /// <param name="_Shader">The shader to render.</param>
        /// <param name="_Settings">The settings to check.</param>
        /// <returns>The first problem as a sentence, or <see langword="null"/> if there is none.</returns>
        private static string FindProblem(Shader _Shader, Settings _Settings)
        {
            var _columns = _Settings.Times.Length * _Settings.Yaws.Length;

            if (_Shader == null)
            {
                return "no material or shader. Give a project path such as Assets/Water.mat, or the name of a shader.";
            }

            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                return "no graphics device. Start Unity without -nographics.";
            }

            if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset))
            {
                return "the active render pipeline is not URP.";
            }

            if (_columns == 0 || _columns * CELL_SIZE > SystemInfo.maxTextureSize)
            {
                return $"times x yaws gives {_columns} columns; allowed are 1 to {SystemInfo.maxTextureSize / CELL_SIZE}.";
            }

            if (!string.IsNullOrEmpty(_Settings.TimeProperty) && _Shader.FindPropertyIndex(_Settings.TimeProperty) < 0)
            {
                return $"shader '{_Shader.name}' has no property '{_Settings.TimeProperty}'.";
            }

            var _isPng = string.IsNullOrEmpty(_Settings.OutputPath) || _Settings.OutputPath.EndsWith(".png", StringComparison.OrdinalIgnoreCase);
            return _isPng ? null : $"the output path '{_Settings.OutputPath}' does not end with .png.";
        }

        /// <summary>
        /// Chooses the shape that fits the contract of the shader.
        /// </summary>
        /// <param name="_Material">The material to render.</param>
        /// <returns>Any shape except <see cref="Shape.Auto"/>.</returns>
        private static Shape GuessShape(Material _Material)
        {
            if (_Material.HasProperty("_StencilComp"))
            {
                return Shape.UguiImage;
            }

            if (_Material.GetTag("CanUseSpriteAtlas", false) == "True")
            {
                return Shape.Sprite;
            }

            return _Material.GetTag("PreviewType", false) == "Plane" ? Shape.Quad : Shape.Sphere;
        }

        /// <summary>
        /// Compiles every pass with the keywords of the material, so that errors are known before rendering.
        /// </summary>
        /// <param name="_Material">The material whose passes are compiled.</param>
        /// <returns>True if the shader has no errors and can run here, false otherwise.</returns>
        private static bool Compile(Material _Material)
        {
            for (var _pass = 0; _pass < _Material.passCount; _pass++)
            {
                ShaderUtil.CompilePass(_Material, _pass, true);
            }

            return !ShaderUtil.ShaderHasError(_Material.shader) && _Material.shader.isSupported;
        }

        /// <summary>
        /// Writes the text file and logs every shader error.
        /// </summary>
        /// <param name="_Shader">The rendered shader.</param>
        /// <param name="_Shape">The shape that was used.</param>
        /// <param name="_ImagePath">Full path of the PNG; the text file gets the same name.</param>
        /// <param name="_Settings">The settings that were used.</param>
        /// <returns>True if the shader has no errors and the PNG exists, false otherwise.</returns>
        private static bool WriteReport(Shader _Shader, Shape _Shape, string _ImagePath, Settings _Settings)
        {
            // Rendering compiles further variants, for example with shadow keywords, so the messages are read after it.
            var _messages = ShaderUtil.GetShaderMessages(_Shader);
            var _succeeded = File.Exists(_ImagePath) && !ShaderUtil.ShaderHasError(_Shader);
            var _columns = _Settings.Times.SelectMany(_Time => _Settings.Yaws.Select(_Yaw =>
                FormattableString.Invariant($"time {_Time} yaw {_Yaw}")));

            var _report = new StringBuilder();
            _report.AppendLine($"shader: {_Shader.name}").AppendLine($"shape: {_Shape}");
            _report.AppendLine($"sheet: {(File.Exists(_ImagePath) ? _ImagePath : "not rendered")}");
            _report.AppendLine("rows from the top: dark, mid, bright background");
            _report.AppendLine("columns from the left: " + string.Join(" | ", _columns));
            _report.AppendLine(_messages.Length == 0 ? "messages: none" : "messages:");

            if (!_Shader.isSupported)
            {
                _report.AppendLine("Error: no SubShader runs with this GPU and render pipeline (check the RenderPipeline tag).");
            }

            foreach (var _message in _messages)
            {
                var _line = $"{_message.severity}: {_message.message} ({_message.file}:{_message.line}, {_message.platform}) {_message.messageDetails}";
                _report.AppendLine(_line);

                if (_message.severity == ShaderCompilerMessageSeverity.Error)
                {
                    Debug.LogError($"ShaderPreview: shader '{_Shader.name}' does not compile. {_line}", _Shader);
                }
            }

            var _reportPath = Path.ChangeExtension(_ImagePath, ".txt");
            File.WriteAllText(_reportPath, _report.ToString());

            if (_succeeded)
            {
                Debug.Log($"ShaderPreview: {_ImagePath}");
            }
            else
            {
                Debug.LogError($"ShaderPreview: shader '{_Shader.name}' failed, see {_reportPath}", _Shader);
            }

            return _succeeded;
        }

        /// <summary>
        /// Reads the value that follows a command line argument.
        /// </summary>
        /// <param name="_Name">The argument with its leading dash.</param>
        /// <returns>The value, or <see langword="null"/> if the argument is missing.</returns>
        private static string FindArgument(string _Name)
        {
            var _arguments = Environment.GetCommandLineArgs();
            var _index = Array.IndexOf(_arguments, _Name);
            return _index >= 0 && _index + 1 < _arguments.Length ? _arguments[_index + 1] : null;
        }

        /// <summary>
        /// Parses a comma-separated list with a dot as the decimal separator, whatever the system language is.
        /// </summary>
        /// <param name="_List">The list, for example <c>0,0.5,1</c>, or <see langword="null"/>.</param>
        /// <returns>The numbers, or <see langword="null"/> without a list.</returns>
        private static float[] ParseNumbers(string _List) =>
            _List?.Split(',').Select(_Number => float.Parse(_Number, CultureInfo.InvariantCulture)).ToArray();
        #endregion
    }
}
#endif
