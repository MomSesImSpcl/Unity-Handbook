using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
#if MOMSESIMSPCL_UGUI
using UnityEditor;
using UnityEngine.UI;
#endif

namespace MomSesImSpcl.Utilities.Tests
{
    /// <summary>
    /// Edit Mode tests of the components that move a light or feed a shader: <see cref="LightMotion"/>, <see cref="UprightSprite"/>, <see cref="PlantField"/>, <see cref="CardTilt"/>, <see cref="SpriteUvRect"/> and <c>UiEffectSize</c>.
    /// </summary>
    internal sealed class ShaderFeedTests
    {
        #region Fields
        /// <summary>
        /// Objects created by a test, destroyed in <see cref="TearDown"/>.
        /// </summary>
        private readonly List<Object> created = new();
        #endregion

        #region Methods
        /// <summary>
        /// Destroys the objects created by the test.
        /// </summary>
        [TearDown]
        public void TearDown()
        {
            foreach (var _object in this.created)
            {
                Object.DestroyImmediate(_object);
            }

            this.created.Clear();
        }

        /// <summary>
        /// Remembers an object for <see cref="TearDown"/>.
        /// </summary>
        /// <param name="_Object">The object.</param>
        /// <typeparam name="T">Its type.</typeparam>
        /// <returns>The object.</returns>
        private T Track<T>(T _Object) where T : Object
        {
            this.created.Add(_Object);
            return _Object;
        }

        /// <summary>
        /// Calls a method that Unity calls only in Play Mode, or that is private.
        /// </summary>
        /// <param name="_Target">The component.</param>
        /// <param name="_Method">Name of the method.</param>
        /// <param name="_Arguments">Its arguments.</param>
        private static void Call(Component _Target, string _Method, params object[] _Arguments)
        {
            _Target.GetType().GetMethod(_Method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(_Target, _Arguments);
        }

        /// <summary>
        /// Another script sets the brightness of a flickering lamp: that is the new average, and stays when the flicker ends.
        /// </summary>
        [Test]
        public void LightMotion_FollowsOtherScripts()
        {
            var _motion = this.Track(new GameObject("Lamp", typeof(Light))).AddComponent<LightMotion>();
            var _light = _motion.GetComponent<Light>();
            _light.intensity = 2f;
            Call(_motion, "OnEnable");
            Call(_motion, "LateUpdate");
            _light.intensity = 10f;
            Call(_motion, "LateUpdate");
            Assert.That(_light.intensity, Is.InRange(8.4f, 11.6f), "15 percent flicker around 10");
            Call(_motion, "OnDisable");
            Assert.AreEqual(10f, _light.intensity);
        }

        /// <summary>
        /// An animation without pictures shows its first one.
        /// </summary>
        [Test]
        public void UprightSprite_WithoutPictures()
        {
            var _sprite = this.Track(new GameObject("Character")).AddComponent<UprightSprite>();
            var _renderer = _sprite.GetComponent<MeshRenderer>();
            Call(_sprite, "Awake");
            Assert.AreEqual(0u, _renderer.GetShaderUserValue());
            _sprite.Play(3, 0);
            Call(_sprite, "Update");
            Assert.AreEqual(3u, _renderer.GetShaderUserValue());
        }

        /// <summary>
        /// The spring reaches its target with the longest step that the field takes and with a shorter one.
        /// </summary>
        /// <param name="_DeltaTime">Length of a step.</param>
        [TestCase(1 / 60f)]
        [TestCase(1 / 240f)]
        public void PlantField_SpringComesToRest(float _DeltaTime)
        {
            float _value = 0f, _speed = 0f, _highest = 0f;

            for (var _i = 0; _i < 600; _i++)
            {
                PlantField.Spring(ref _value, ref _speed, 1f, 120f, 0.25f, _DeltaTime);
                _highest = Mathf.Max(_highest, _value);
            }

            Assert.AreEqual(1f, _value, 0.001f);
            Assert.That(_highest, Is.LessThan(2f));
        }

        /// <summary>
        /// Plants bend away from a character on both sides, swing back after it has left, and rest at 0. Also left of the origin.
        /// </summary>
        /// <param name="_X">Place of the character.</param>
        [TestCase(5f)]
        [TestCase(-37f)]
        public void PlantField_BendsAndRests(float _X)
        {
            var _field = this.Track(new GameObject("Field")).AddComponent<PlantField>();
            Call(_field, "Awake");
            var _feet = this.Track(new GameObject("Feet")).transform;
            _feet.position = new Vector3(_X, 0f, 0f);
            _field.Add(_feet, 0.6f);

            for (var _i = 0; _i < 60; _i++)
            {
                _field.Step(_X, 1 / 60f);
            }

            Assert.IsFalse(_field.Resting);
            Assert.That(_field.BendAt(_X + 0.2f), Is.GreaterThan(0.3f), "right of the character");
            Assert.That(_field.BendAt(_X - 0.2f), Is.LessThan(-0.3f), "left of the character");
            Assert.AreEqual(0f, _field.BendAt(_X + 2f));

            _field.Step(_X, 5f);
            Assert.That(Mathf.Abs(_field.BendAt(_X + 0.2f)), Is.LessThan(2f), "a long hitch does not throw the plants around");
            _field.Step(_X, 0f);
            Assert.That(_field.BendAt(_X + 0.2f), Is.GreaterThan(0.3f), "a pause keeps the bend");

            _field.Remove(_feet);

            for (var _i = 0; _i < 600 && !_field.Resting; _i++)
            {
                _field.Step(_X, 1 / 60f);
            }

            Assert.IsTrue(_field.Resting);
            Assert.AreEqual(0f, _field.BendAt(_X + 0.2f));
        }

        /// <summary>
        /// A place that comes into view uses a cell again: nothing of the old place is left there.
        /// </summary>
        [Test]
        public void PlantField_NewPlacesStartAtRest()
        {
            var _field = this.Track(new GameObject("Field")).AddComponent<PlantField>();
            Call(_field, "Awake");
            var _feet = this.Track(new GameObject("Feet")).transform;
            _field.Add(_feet, 0.6f);
            _field.Step(0f, 0.1f);
            Assert.AreNotEqual(0f, _field.BendAt(0.2f));
            _field.Step(32f, 0.1f);
            Assert.AreEqual(0f, _field.BendAt(32.2f));
        }

        /// <summary>
        /// The tilt for the shader is the slope of the view in the space of the card.
        /// </summary>
        /// <param name="_X">Pointer, left to right.</param>
        /// <param name="_Y">Pointer, bottom to top.</param>
        [TestCase(1f, 0f)]
        [TestCase(-0.5f, 0f)]
        [TestCase(0f, 1f)]
        public void CardTilt_MatchesTheView(float _X, float _Y)
        {
            var _card = this.Track(new GameObject("Card")).AddComponent<CardTilt>();
            Call(_card, "Awake");
            Call(_card, "ApplyTilt", new Vector2(_X, _Y));
            var _view = _card.transform.InverseTransformDirection(Vector3.back); // from the card to a viewer in front of it
            Assert.AreEqual(_view.x / -_view.z, _card.Tilt.x, 1e-4f);
            Assert.AreEqual(_view.y / -_view.z, _card.Tilt.y, 1e-4f);
            Assert.AreEqual(Mathf.Tan(12f * Mathf.Deg2Rad) * (_X == -0.5f ? 0.4945f : 1f), _card.Tilt.magnitude, 1e-3f);
            Call(_card, "OnDisable");
            Assert.AreEqual(Quaternion.identity, _card.transform.localRotation);
        }

        /// <summary>
        /// The area of a sprite in its sheet reaches the renderer, also after a change.
        /// </summary>
        [Test]
        public void SpriteUvRect_FollowsTheSprite()
        {
            var _texture = this.Track(new Texture2D(64, 32));
            var _right = this.Track(Sprite.Create(_texture, new Rect(32f, 0f, 32f, 32f), Vector2.zero, 32f, 0, SpriteMeshType.FullRect));
            var _corner = this.Track(Sprite.Create(_texture, new Rect(0f, 16f, 16f, 16f), Vector2.zero, 32f, 0, SpriteMeshType.FullRect));
            var _renderer = this.Track(new GameObject("Sprite")).AddComponent<SpriteRenderer>();
            _renderer.sprite = _right;
            _renderer.gameObject.AddComponent<SpriteUvRect>();
            var _block = new MaterialPropertyBlock();
            _renderer.GetPropertyBlock(_block);
            Assert.AreEqual(new Vector4(0.5f, 0f, 0.5f, 1f), _block.GetVector("_SpriteRect"));
            _renderer.sprite = _corner;
            _renderer.GetPropertyBlock(_block);
            Assert.AreEqual(new Vector4(0f, 0.5f, 0.25f, 0.5f), _block.GetVector("_SpriteRect"));
        }

#if MOMSESIMSPCL_UGUI
        /// <summary>
        /// The graphic renders with a copy of the material that knows its size and keeps values that were set, and gets the original back.
        /// </summary>
        [Test]
        public void UiEffectSize_FillsACopy()
        {
            const string SOURCE = "Shader \"Hidden/UiEffectSizeTest\" { Properties { _MainTex (\"\", 2D) = \"white\" {} _RectSize (\"\", Vector) = (0,0,0,0) _SpriteRect (\"\", Vector) = (0,0,0,0) _Fill (\"\", Float) = 0 } SubShader { Pass { Color (1,1,1,1) } } }";
            var _material = this.Track(new Material(this.Track(ShaderUtil.CreateShaderAsset(SOURCE, false))));
            var _image = this.Track(new GameObject("Canvas", typeof(Canvas))).AddComponent<RawImage>();
            _image.material = _material;
            _image.uvRect = new Rect(0.25f, 0f, 0.5f, 1f);
            var _effect = _image.gameObject.AddComponent<UiEffectSize>();
            _effect.SetFloat(Shader.PropertyToID("_Fill"), 0.7f);

            var _shown = _image.materialForRendering;
            Assert.AreNotSame(_material, _shown);
            Assert.AreEqual(0.7f, _shown.GetFloat("_Fill"));
            Assert.AreEqual(new Vector4(0.25f, 0f, 0.5f, 1f), _shown.GetVector("_SpriteRect"));
            Assert.AreEqual(_image.GetPixelAdjustedRect().size, (Vector2)_shown.GetVector("_RectSize"));
            Assert.AreEqual(0f, _material.GetFloat("_Fill"), "the asset stays as it is");

            _effect.enabled = false;
            Assert.AreSame(_material, _image.materialForRendering);
        }
#endif
        #endregion
    }
}
