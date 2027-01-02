using UnityEngine;

namespace MomSesImSpcl.Utilities
{
    /// <summary>
    /// Tilts a card toward or away from a pointer and gives the same tilt to its shader, for a holo foil or a moving highlight. <br/>
    /// Call <see cref="SetPointer"/> from any input: mouse, touch, gamepad stick or gyroscope. <br/>
    /// The shader reads the vector <c>_Tilt</c>: xy is the tangent of the angle between card and viewer, about 0.21 at 12 degrees, the same value that the view direction in tangent space gives as <c>v.xy / v.z</c>. <br/>
    /// <i>For a uGUI card leave the renderer empty and call <see cref="UiEffectSize.SetVector"/> with <see cref="Tilt"/> in <c>LateUpdate</c>.</i>
    /// </summary>
    /// <remarks>
    /// Performance: no allocation after <c>Awake</c>, which copies the material; safe on hot paths. At rest a frame costs one comparison.
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class CardTilt : MonoBehaviour
    {
        #region Constants
        /// <summary>
        /// Squared distance to the target below which the movement ends.
        /// </summary>
        private const float SETTLED_SQUARE = 1e-6f;
        #endregion

        #region Inspector Fields
        [EditorTooltip("Largest rotation in degrees. Above 0 the side under the pointer moves away from the viewer, below 0 toward it.")]
        [SerializeField, Range(-45f, 45f)] private float maxAngle = 12f;
        [EditorTooltip("Speed of the movement: after 1 / value seconds 63 percent of the way is done, at any frame rate.")]
        [SerializeField, Min(0.1f)] private float sharpness = 10f;
        [EditorTooltip("Receives the tilt as _Tilt in its first material. Leave empty if only the rotation is needed.")]
        [SerializeField] private Renderer cardRenderer;
        #endregion

        #region Fields
        /// <summary>
        /// Id of the vector property that receives <see cref="Tilt"/>.
        /// </summary>
        private static readonly int tiltId = Shader.PropertyToID("_Tilt");
        /// <summary>
        /// The own copy of the material of <see cref="cardRenderer"/>, or <see langword="null"/>.
        /// </summary>
        private Material material;
        /// <summary>
        /// Rotation without tilt.
        /// </summary>
        private Quaternion restRotation;
        /// <summary>
        /// The pointer position that the movement runs to.
        /// </summary>
        private Vector2 target;
        /// <summary>
        /// The smoothed pointer position, each axis from -1 to 1.
        /// </summary>
        private Vector2 current;
        #endregion

        #region Properties
        /// <summary>
        /// The view slope for the shader: tangent of the angle to the viewer along the width (x) and height (y).
        /// </summary>
        public Vector2 Tilt { get; private set; }
        #endregion

        #region Methods
        /// <summary>
        /// Sets where the pointer is over the card. <br/><i>Call it with zero when the pointer leaves.</i>
        /// </summary>
        /// <param name="_Normalized">0 in the middle, -1 and 1 at the edges; values outside are clamped.</param>
        public void SetPointer(Vector2 _Normalized)
        {
            // A card without a size gives NaN, which the smoothing would never lose again.
            if (float.IsNaN(_Normalized.x) || float.IsNaN(_Normalized.y))
            {
                _Normalized = Vector2.zero;
            }

            this.target = new Vector2(Mathf.Clamp(_Normalized.x, -1f, 1f), Mathf.Clamp(_Normalized.y, -1f, 1f));
        }

        /// <summary>
        /// Remembers the rotation and copies the material.
        /// </summary>
        private void Awake()
        {
            this.restRotation = base.transform.localRotation;

            if (this.cardRenderer != null)
            {
                this.material = this.cardRenderer.material;
            }
        }

        /// <summary>
        /// Moves the tilt toward the pointer.
        /// </summary>
        private void Update()
        {
            if (this.current == this.target)
            {
                return;
            }

            // Unscaled, so that cards still move in a paused game.
            var _blend = 1f - Mathf.Exp(-this.sharpness * Time.unscaledDeltaTime);
            var _next = Vector2.LerpUnclamped(this.current, this.target, _blend);
            this.ApplyTilt((this.target - _next).sqrMagnitude < SETTLED_SQUARE ? this.target : _next);
        }

        /// <summary>
        /// Lays the card flat.
        /// </summary>
        private void OnDisable()
        {
            this.target = Vector2.zero;
            this.ApplyTilt(Vector2.zero);
        }

        /// <summary>
        /// Destroys the copy of the material.
        /// </summary>
        private void OnDestroy()
        {
            // Renderer.material creates a copy that nobody else destroys.
            Destroy(this.material);
        }

        /// <summary>
        /// Sets rotation, <see cref="Tilt"/> and the material.
        /// </summary>
        /// <param name="_Pointer">The smoothed pointer position, each axis from -1 to 1.</param>
        private void ApplyTilt(Vector2 _Pointer)
        {
            this.current = _Pointer;
            var _angles = new Vector2(_Pointer.y, -_Pointer.x) * this.maxAngle;
            base.transform.localRotation = this.restRotation * Quaternion.Euler(_angles.x, _angles.y, 0f);
            this.Tilt = new Vector2(Mathf.Tan(_angles.y * Mathf.Deg2Rad), -Mathf.Tan(_angles.x * Mathf.Deg2Rad));

            if (this.material != null)
            {
                this.material.SetVector(tiltId, this.Tilt);
            }
        }
        #endregion
    }
}
