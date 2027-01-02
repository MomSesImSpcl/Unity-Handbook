#if MOMSESIMSPCL_PARTICLESYSTEM && MOMSESIMSPCL_IMAGECONVERSION
using System;
using System.IO;
using MomSesImSpcl.Utilities.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace MomSesImSpcl.Utilities.Tests
{
    /// <summary>
    /// Edit Mode tests of <see cref="EffectCapture"/>.
    /// </summary>
    internal sealed class EffectCaptureTests
    {
        #region Constants
        /// <summary>
        /// The prefab that the tests create.
        /// </summary>
        private const string PREFAB = "Assets/EffectCaptureTest.prefab";
        #endregion

        #region Methods
        /// <summary>
        /// Leaves the tests out where nothing can be rendered.
        /// </summary>
        [SetUp]
        public void SetUp()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                Assert.Ignore("no graphics device");
            }
        }

        /// <summary>
        /// Deletes the prefab.
        /// </summary>
        [TearDown]
        public void TearDown()
        {
            AssetDatabase.DeleteAsset(PREFAB);
        }

        /// <summary>
        /// Saves an object as the prefab.
        /// </summary>
        /// <param name="_Components">Its components.</param>
        private static void CreatePrefab(params Type[] _Components)
        {
            var _object = new GameObject("Effect", _Components);
            PrefabUtility.SaveAsPrefabAsset(_object, PREFAB);
            Object.DestroyImmediate(_object);
        }

        /// <summary>
        /// Writes both sheets, one column per time, and finds particles in them.
        /// </summary>
        [Test]
        public void Capture_WritesBothSheets()
        {
            CreatePrefab(typeof(ParticleSystem));
            var _path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".png");
            var _layers = Path.ChangeExtension(_path, null) + "_layers.png";
            var _sheet = new Texture2D(1, 1);

            try
            {
                var _report = EffectCapture.Capture(PREFAB, _path, new[] { 1f, 2f });
                StringAssert.Contains("t=2.00 EffectCaptureTest(Clone): ", _report);
                StringAssert.DoesNotContain("INVISIBLE", _report);
                StringAssert.DoesNotContain(" 0 particles", _report);
                _sheet.LoadImage(File.ReadAllBytes(_path));
                Assert.AreEqual(new Vector2Int(512, 768), new Vector2Int(_sheet.width, _sheet.height));
                _sheet.LoadImage(File.ReadAllBytes(_layers));
                Assert.AreEqual(new Vector2Int(512, 256), new Vector2Int(_sheet.width, _sheet.height));
            }
            finally
            {
                Object.DestroyImmediate(_sheet);
                File.Delete(_path);
                File.Delete(_layers);
            }
        }

        /// <summary>
        /// A prefab that draws nothing is named in the error.
        /// </summary>
        [Test]
        public void Capture_NothingToDraw()
        {
            CreatePrefab();
            var _error = Assert.Throws<ArgumentException>(() => EffectCapture.Capture(PREFAB, "unused.png", new[] { 1f }));
            StringAssert.Contains(PREFAB, _error.Message);
        }
        #endregion
    }
}
#endif
