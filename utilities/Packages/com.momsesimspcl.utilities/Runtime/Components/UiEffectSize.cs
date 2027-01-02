#if MOMSESIMSPCL_UGUI
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Sprites;
using UnityEngine.UI;

namespace MomSesImSpcl.Utilities
{
    /// <summary>
    /// Writes size, sprite area and own values into a private copy of the material of a <see cref="Graphic"/>. <br/>
    /// <i>The copy is made from the material that masking has already changed, so <see cref="Mask"/> keeps working.</i>
    /// </summary>
    /// <remarks>
    /// Needs a material with <c>_RectSize</c> and <c>_SpriteRect</c> on the graphic. Place this component below the graphic, and below a <see cref="Mask"/> on the same object, because uGUI asks the components in that order. <br/>
    /// Performance: one material per object, which is therefore not batched with others. <see cref="SetFloat"/> and <see cref="SetVector"/> are safe on hot paths.
    /// </remarks>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Graphic))]
    public sealed class UiEffectSize : UIBehaviour, IMaterialModifier
    {
        #region Fields
        /// <summary>
        /// Id of <c>_RectSize</c>: width and height of the rect in UI units.
        /// </summary>
        private static readonly int rectSizeId = Shader.PropertyToID("_RectSize");
        /// <summary>
        /// Id of <c>_SpriteRect</c>: corner and size of the shown area in the texture, 0 to 1.
        /// </summary>
        private static readonly int spriteRectId = Shader.PropertyToID("_SpriteRect");
        /// <summary>
        /// Values of <see cref="SetFloat"/>, kept because uGUI can ask for a fresh material at any time.
        /// </summary>
        private readonly Dictionary<int, float> floats = new Dictionary<int, float>();
        /// <summary>
        /// Values of <see cref="SetVector"/>, kept for the same reason as <see cref="floats"/>.
        /// </summary>
        private readonly Dictionary<int, Vector4> vectors = new Dictionary<int, Vector4>();
        /// <summary>
        /// The graphic on the same object.
        /// </summary>
        private Graphic graphic;
        /// <summary>
        /// The private copy, or <see langword="null"/> before the first rebuild.
        /// </summary>
        private Material material;
        #endregion

        #region Methods
        /// <summary>
        /// Changes a number of the shader, for example a fill amount. <br/>
        /// <i>Cheap enough for every frame: no Canvas rebuild, no allocation after the first call per property.</i>
        /// </summary>
        /// <param name="_PropertyId">Id from <see cref="Shader.PropertyToID"/>.</param>
        /// <param name="_Value">The new value.</param>
        public void SetFloat(int _PropertyId, float _Value)
        {
            this.floats[_PropertyId] = _Value;

            if (this.material != null)
            {
                this.material.SetFloat(_PropertyId, _Value);
            }
        }

        /// <summary>
        /// Changes a vector or color of the shader. <br/>
        /// <i>A color has to be passed in linear space: <c>color.linear</c> if the project uses linear color space.</i>
        /// </summary>
        /// <param name="_PropertyId">Id from <see cref="Shader.PropertyToID"/>.</param>
        /// <param name="_Value">The new value.</param>
        public void SetVector(int _PropertyId, Vector4 _Value)
        {
            this.vectors[_PropertyId] = _Value;

            if (this.material != null)
            {
                this.material.SetVector(_PropertyId, _Value);
            }
        }

        /// <summary>
        /// Called by uGUI: fills the private copy and returns it.
        /// </summary>
        /// <param name="_BaseMaterial">The material so far.</param>
        /// <returns>The copy, or the given material while this component is disabled.</returns>
        public Material GetModifiedMaterial(Material _BaseMaterial)
        {
            if (!base.IsActive())
            {
                return _BaseMaterial;
            }

            if (this.material == null)
            {
                this.material = new Material(_BaseMaterial) { hideFlags = HideFlags.HideAndDontSave };
            }
            else
            {
                this.material.shader = _BaseMaterial.shader;
                this.material.CopyPropertiesFromMaterial(_BaseMaterial);
            }

            foreach (var _entry in this.floats)
            {
                this.material.SetFloat(_entry.Key, _entry.Value);
            }

            foreach (var _entry in this.vectors)
            {
                this.material.SetVector(_entry.Key, _entry.Value);
            }

            this.WriteRects();
            return this.material;
        }

        /// <summary>
        /// Follows changes of size and sprite.
        /// </summary>
        protected override void OnEnable()
        {
            base.OnEnable();
            this.graphic = base.GetComponent<Graphic>();
            // Fires for a new size and for a new sprite. A sprite from the same atlas does not refresh the material.
            this.graphic.RegisterDirtyVerticesCallback(this.WriteRects);
            this.graphic.SetMaterialDirty();
        }

        /// <summary>
        /// Gives the original material back and destroys the copy.
        /// </summary>
        protected override void OnDisable()
        {
            this.graphic.UnregisterDirtyVerticesCallback(this.WriteRects);
            // Makes the graphic drop the copy before the next frame is drawn.
            this.graphic.SetMaterialDirty();

            if (Application.isPlaying)
            {
                Destroy(this.material);
            }
            else
            {
                DestroyImmediate(this.material);
            }

            this.material = null;
            base.OnDisable();
        }

        /// <summary>
        /// Writes the current size and sprite area into <see cref="material"/>.
        /// </summary>
        private void WriteRects()
        {
            if (this.material == null)
            {
                return;
            }

            this.material.SetVector(rectSizeId, this.graphic.GetPixelAdjustedRect().size);
            this.material.SetVector(spriteRectId, this.FindSpriteRect());
        }

        /// <summary>
        /// Finds the part of the texture that the graphic shows.
        /// </summary>
        /// <returns>Corner in xy and size in zw, 0 to 1; the whole texture for a graphic without a sprite.</returns>
        private Vector4 FindSpriteRect()
        {
            if (this.graphic is RawImage _rawImage)
            {
                var _uvRect = _rawImage.uvRect;
                return new Vector4(_uvRect.x, _uvRect.y, _uvRect.width, _uvRect.height);
            }

            if (this.graphic is Image _image && _image.overrideSprite != null)
            {
                var _corners = DataUtility.GetOuterUV(_image.overrideSprite);
                return new Vector4(_corners.x, _corners.y, _corners.z - _corners.x, _corners.w - _corners.y);
            }

            return new Vector4(0f, 0f, 1f, 1f);
        }
        #endregion
    }
}
#endif
