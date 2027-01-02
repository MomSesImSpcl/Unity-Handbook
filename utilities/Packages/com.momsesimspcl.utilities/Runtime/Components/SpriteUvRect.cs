using UnityEngine;

namespace MomSesImSpcl.Utilities
{
    /// <summary>
    /// Writes the texture area of the current sprite as <c>_SpriteRect</c> to the <see cref="SpriteRenderer"/>, so that an effect can use coordinates from 0 to 1 over the sprite: <c>(uv - _SpriteRect.xy) / _SpriteRect.zw</c>. <br/>
    /// Add it to every SpriteRenderer whose sprite comes from an atlas or a sprite sheet. <br/>
    /// <i>Works for tightly packed sprites too, where <see cref="Sprite.textureRect"/> throws an exception.</i> <br/>
    /// <b>Not for atlases with Allow Rotation: a rotated sprite would need more than an offset and a size.</b>
    /// </summary>
    /// <remarks>
    /// Performance: nothing per frame. Every change of the sprite allocates an array with its corners.
    /// </remarks>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class SpriteUvRect : MonoBehaviour
    {
        #region Fields
        /// <summary>
        /// Id of <c>_SpriteRect</c>: corner in xy and size in zw, 0 to 1.
        /// </summary>
        private static readonly int spriteRectId = Shader.PropertyToID("_SpriteRect");
        /// <summary>
        /// The renderer on the same object.
        /// </summary>
        private SpriteRenderer spriteRenderer;
        /// <summary>
        /// Carries the value to <see cref="spriteRenderer"/> without a material copy.
        /// </summary>
        private MaterialPropertyBlock block;
        #endregion

        #region Methods
        /// <summary>
        /// Follows changes of the sprite.
        /// </summary>
        private void OnEnable()
        {
            this.block ??= new MaterialPropertyBlock();
            this.spriteRenderer = base.GetComponent<SpriteRenderer>();
            this.spriteRenderer.RegisterSpriteChangeCallback(this.WriteRect);
            this.WriteRect(this.spriteRenderer);
        }

        /// <summary>
        /// Stops following.
        /// </summary>
        private void OnDisable()
        {
            this.spriteRenderer.UnregisterSpriteChangeCallback(this.WriteRect);
        }

        /// <summary>
        /// Writes the area of the current sprite; keeps the old one while there is no sprite.
        /// </summary>
        /// <param name="_SpriteRenderer">The renderer whose sprite has changed.</param>
        private void WriteRect(SpriteRenderer _SpriteRenderer)
        {
            var _sprite = _SpriteRenderer.sprite;

            if (_sprite == null)
            {
                return;
            }

            // shortcut: Sprite.uv allocates an array per sprite change, cache the rect per sprite if animations change it often.
            var _uvs = _sprite.uv;
            var _min = _uvs[0];
            var _max = _uvs[0];

            foreach (var _uv in _uvs)
            {
                _min = Vector2.Min(_min, _uv);
                _max = Vector2.Max(_max, _uv);
            }

            // Read first, because the block replaces everything that other scripts have set on this renderer.
            _SpriteRenderer.GetPropertyBlock(this.block);
            this.block.SetVector(spriteRectId, new Vector4(_min.x, _min.y, _max.x - _min.x, _max.y - _min.y));
            _SpriteRenderer.SetPropertyBlock(this.block);
        }
        #endregion
    }
}
