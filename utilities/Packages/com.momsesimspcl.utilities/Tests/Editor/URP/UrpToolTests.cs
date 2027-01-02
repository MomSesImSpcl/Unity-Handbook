using System;
using System.IO;
using System.Linq;
using System.Reflection;
using MomSesImSpcl.Utilities.URP;
using MomSesImSpcl.Utilities.URP.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace MomSesImSpcl.Utilities.Tests
{
    /// <summary>
    /// Edit Mode tests of <see cref="PostLook"/>, <see cref="LightLook"/>, <c>ShaderPreview</c> and <see cref="CachedLampShadows"/>. <br/>
    /// <i>The ones that render run only in a project that uses URP and has a graphics device.</i>
    /// </summary>
    internal sealed class UrpToolTests
    {
        #region Constants
        /// <summary>
        /// The profile that the tests create.
        /// </summary>
        private const string PROFILE = "Assets/UrpToolTest/Look.asset";
        #endregion

        #region Fields
        /// <summary>
        /// Folder for the pictures.
        /// </summary>
        private string folder;
        #endregion

        #region Methods
        /// <summary>
        /// Opens an empty scene.
        /// </summary>
        [SetUp]
        public void SetUp()
        {
            this.folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        }

        /// <summary>
        /// Deletes everything that a test has written.
        /// </summary>
        [TearDown]
        public void TearDown()
        {
            AssetDatabase.DeleteAsset(Path.GetDirectoryName(PROFILE));
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);

            if (Directory.Exists(this.folder))
            {
                Directory.Delete(this.folder, true);
            }
        }

        /// <summary>
        /// Leaves a test out where URP cannot render.
        /// </summary>
        private static void NeedUrp()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset)
            {
                Assert.Ignore("needs URP as the active render pipeline and a graphics device");
            }
        }

        /// <summary>
        /// Creates a camera, a floor and a box under a lamp with shadows.
        /// </summary>
        /// <returns>The camera.</returns>
        private static Camera CreateRoom()
        {
            var _camera = new GameObject("Camera").AddComponent<Camera>();
            _camera.tag = "MainCamera";
            _camera.transform.SetPositionAndRotation(new Vector3(0f, 5f, -5f), Quaternion.Euler(45f, 0f, 0f));
            var _material = new Material(Shader.Find("Universal Render Pipeline/Lit"));

            foreach (var (_name, _position, _scale) in new[] { ("Floor", Vector3.zero, new Vector3(10f, 0.1f, 10f)), ("Box", new Vector3(0f, 1.5f, 0f), new Vector3(1f, 3f, 1f)) })
            {
                var _object = new GameObject(_name, typeof(MeshFilter), typeof(MeshRenderer));
                _object.GetComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                _object.GetComponent<MeshRenderer>().sharedMaterial = _material;
                _object.transform.position = _position;
                _object.transform.localScale = _scale;
            }

            return _camera;
        }

        /// <summary>
        /// Renders a picture and returns the brightness of its pixels.
        /// </summary>
        /// <param name="_Camera">The camera.</param>
        /// <returns>0 to 1 per pixel.</returns>
        private static float[] Brightness(Camera _Camera)
        {
            var _picture = PostLook.Shoot(_Camera, 160, 90);
            var _pixels = Array.ConvertAll(_picture.GetPixels(), _Pixel => _Pixel.grayscale);
            Object.DestroyImmediate(_picture);
            return _pixels;
        }

        /// <summary>
        /// Share of pixels that differ clearly.
        /// </summary>
        /// <param name="_A">The first picture.</param>
        /// <param name="_B">The second picture.</param>
        /// <returns>0 to 1.</returns>
        private static float Difference(float[] _A, float[] _B) => _A.Where((_Value, _I) => Mathf.Abs(_Value - _B[_I]) > 0.05f).Count() / (float)_A.Length;

        /// <summary>
        /// A second run with the same path keeps the asset and switches off what it does not set.
        /// </summary>
        [Test]
        public void PostLook_UpdatesItsProfile()
        {
            new PostLook(PROFILE).Glow(1.1f, 0.5f, 0.7f, "#FF8000");
            var _profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(PROFILE);
            Assert.IsTrue(_profile.TryGet(out Bloom _bloom));
            Assert.AreEqual(0.5f, _bloom.intensity.value);
            Assert.AreEqual(1f, _bloom.tint.value.r, 0.01f);
            Assert.IsTrue(_bloom.intensity.overrideState);

            new PostLook(PROFILE).Edges(0.3f, 0.5f);
            Assert.AreSame(_profile, AssetDatabase.LoadAssetAtPath<VolumeProfile>(PROFILE));
            Assert.IsFalse(_bloom.intensity.overrideState);
            Assert.IsTrue(_profile.TryGet(out Vignette _vignette) && _vignette.intensity.overrideState);
            Assert.Throws<ArgumentException>(() => new PostLook(PROFILE).Glow(1f, 1f, 1f, "orange-ish"));
        }

        /// <summary>
        /// Finds numbered copies, but no longer names.
        /// </summary>
        [Test]
        public void LightLook_FindsParts()
        {
            foreach (var _name in new[] { "Lamp", "lamp (1)", "Lamp_2", "LampPole", "Old Lamp" })
            {
                new GameObject(_name, typeof(MeshRenderer));
            }

            CollectionAssert.AreEquivalent(new[] { "Lamp", "lamp (1)", "Lamp_2" }, Array.ConvertAll(LightLook.Parts("Lamp"), _Part => _Part.name));
            Assert.AreEqual(3, LightLook.Places("Lamp").Length);
        }

        /// <summary>
        /// Lights a dark room, adds a look, and writes both pictures.
        /// </summary>
        [Test]
        public void Looks_ChangeThePicture()
        {
            NeedUrp();
            var _camera = CreateRoom();
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = Color.black;
            var _dark = Brightness(_camera);
            var _light = new LightLook(_camera);
            _light.Ambient("#202020", "#202020", "#202020");
            _light.Lamp("Lamp", new Vector3(1f, 3f, 0f), "2700K", 2f, 3f);
            var _report = _light.Save(Path.Combine(this.folder, "light.png"));
            FileAssert.Exists(Path.Combine(this.folder, "light.png"));
            StringAssert.Contains("with: brightness", _report);
            Assert.That(Brightness(_camera).Average(), Is.GreaterThan(_dark.Average() + 0.05f));

            var _pipeline = UniversalRenderPipeline.asset;
            var (_hdr, _mode) = (_pipeline.supportsHDR, _pipeline.colorGradingMode);

            try
            {
                var _look = new PostLook(PROFILE);
                _look.Tone(TonemappingMode.Neutral, -2f, 0f, 0f, 0f, 0f);
                var _volume = _look.Apply(_camera);
                var _lit = Brightness(_camera).Average();
                StringAssert.Contains("with: brightness", PostLook.Capture(_camera, _volume, Path.Combine(this.folder, "look.png"), 160, 90));
                _volume.enabled = false;
                Assert.That(Brightness(_camera).Average(), Is.GreaterThan(_lit * 1.5f), "two stops brighter without the look");
            }
            finally
            {
                (_pipeline.supportsHDR, _pipeline.colorGradingMode) = (_hdr, _mode);
                EditorUtility.SetDirty(_pipeline);
                AssetDatabase.SaveAssets();
            }
        }

#if MOMSESIMSPCL_UGUI
        /// <summary>
        /// Writes sheet and report for a shader of URP, and refuses a wrong property.
        /// </summary>
        [Test]
        public void ShaderPreview_RendersASheet()
        {
            NeedUrp();
            var _shader = Shader.Find("Universal Render Pipeline/Lit");
            var _path = Path.Combine(this.folder, "lit.png");
            Assert.IsTrue(ShaderPreview.Render(_shader, new ShaderPreview.Settings { OutputPath = _path }));
            FileAssert.Exists(_path);
            StringAssert.Contains("messages: none", File.ReadAllText(Path.ChangeExtension(_path, ".txt")));
            UnityEngine.TestTools.LogAssert.Expect(LogType.Error, "ShaderPreview: shader 'Universal Render Pipeline/Lit' has no property '_Nothing'.");
            Assert.IsFalse(ShaderPreview.Render(_shader, new ShaderPreview.Settings { OutputPath = _path, TimeProperty = "_Nothing" }));
        }
#endif

        /// <summary>
        /// The cached shadows look like the ones of URP, follow a moved box after <see cref="CachedLampShadows.Redraw"/>, and the lamp gets its own shadows back.
        /// </summary>
        /// <param name="_Type">Type of the lamp.</param>
        [TestCase(LightType.Spot)]
        [TestCase(LightType.Point)]
        public void CachedLampShadows_LookLikeUrp(LightType _Type)
        {
            NeedUrp();

            if (!UniversalRenderPipeline.asset.supportsAdditionalLightShadows)
            {
                Assert.Ignore("needs Additional Lights > Cast Shadows in the URP Asset");
            }

            var _camera = CreateRoom();
            var _light = new GameObject("Lamp").AddComponent<Light>();
            _light.type = _Type;
            _light.transform.SetPositionAndRotation(new Vector3(3f, 4f, 0f), Quaternion.LookRotation(new Vector3(-1f, -1f, 0f)));
            _light.range = 12f;
            _light.spotAngle = 100f;
            _light.intensity = 20f;
            var _plain = Brightness(_camera);
            _light.shadows = LightShadows.Hard;
            var _urp = Brightness(_camera);
            Assert.That(Difference(_plain, _urp), Is.GreaterThan(0.02f), "there is a shadow to compare");

            var _shadows = new GameObject("Shadows").AddComponent<CachedLampShadows>();
            Assert.IsNotNull(Shader.Find("Hidden/CachedLampShadows"));
            Call(_shadows, "Reset");
            Call(_shadows, "OnEnable");

            try
            {
                Assert.AreEqual(LightShadows.None, _light.shadows);
                Assert.That(Difference(_urp, Brightness(_camera)), Is.LessThan(0.01f), "same picture as URP");

                var _box = GameObject.Find("Box").GetComponent<Renderer>();
                _box.transform.position += Vector3.left * 2f;
                _shadows.Redraw(new Bounds(Vector3.zero, Vector3.one * 10f));
                var _moved = Brightness(_camera);
                Assert.That(Difference(_urp, _moved), Is.GreaterThan(0.02f), "the shadow has moved");
                Call(_shadows, "OnDisable");
                Assert.AreEqual(LightShadows.Hard, _light.shadows);
                Assert.That(Difference(_moved, Brightness(_camera)), Is.LessThan(0.01f), "after the box has moved");
            }
            finally
            {
                Object.DestroyImmediate(_shadows.gameObject);
            }
        }

        /// <summary>
        /// Calls a message that Unity sends only in Play Mode.
        /// </summary>
        /// <param name="_Target">The component.</param>
        /// <param name="_Method">Name of the message.</param>
        private static void Call(Component _Target, string _Method)
        {
            _Target.GetType().GetMethod(_Method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(_Target, null);
        }
        #endregion
    }
}
