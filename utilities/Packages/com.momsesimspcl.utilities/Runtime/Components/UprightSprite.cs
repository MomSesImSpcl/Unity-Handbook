using UnityEngine;

namespace MomSesImSpcl.Utilities
{
    /// <summary>
    /// A flat character in a 3D scene: one quad with the pivot at the feet. <br/>
    /// All of them share mesh and material; the picture is the user value of the <see cref="Renderer"/>, which the shader reads as <c>unity_RendererUserValue</c>. <br/>
    /// <i>Needs a shader that turns the card to the camera and finds the picture in the sheet.</i>
    /// </summary>
    /// <remarks>
    /// Performance: no allocation after the first <c>Awake</c>; safe on hot paths. The renderer is touched only when the picture changes.
    /// </remarks>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class UprightSprite : MonoBehaviour
    {
        #region Inspector Fields
        [EditorTooltip("World units. A negative width looks the other way.")]
        [SerializeField] private Vector2 size = new(1, 1.5f);
        [EditorTooltip("Speed of every animation. 0 holds the first picture.")]
        [SerializeField, Min(0)] private float picturesPerSecond = 8;
        #endregion

        #region Fields
        /// <summary>
        /// The mesh of all cards.
        /// </summary>
        private static Mesh quad;
        /// <summary>
        /// The renderer on the same object.
        /// </summary>
        private MeshRenderer meshRenderer;
        /// <summary>
        /// First picture of the animation.
        /// </summary>
        private int first;
        /// <summary>
        /// Number of pictures of the animation.
        /// </summary>
        private int count = 1;
        /// <summary>
        /// The picture that the renderer shows; <c>-1</c> before the first.
        /// </summary>
        private int shown = -1;
        /// <summary>
        /// Pictures since the animation began.
        /// </summary>
        private float time;
        #endregion

        #region Methods
        /// <summary>
        /// Sets mesh, size and the first picture.
        /// </summary>
        private void Awake()
        {
            if (quad == null)
            {
                quad = NewQuad();
            }

            base.GetComponent<MeshFilter>().sharedMesh = quad;
            this.meshRenderer = base.GetComponent<MeshRenderer>();
            base.transform.localScale = new Vector3(this.size.x, this.size.y, Mathf.Abs(this.size.x));
            this.Play(0, 1);
        }

        /// <summary>
        /// Loops over pictures of the sheet, counted from the top left, row by row.
        /// </summary>
        /// <param name="_First">Index of the first picture.</param>
        /// <param name="_Count">Number of pictures; less than 1 counts as 1.</param>
        public void Play(int _First, int _Count)
        {
            this.first = _First;
            this.count = Mathf.Max(_Count, 1);
            this.time = 0;
            this.Show(_First);
        }

        /// <summary>
        /// Moves the animation on.
        /// </summary>
        private void Update()
        {
            this.time += Time.deltaTime * this.picturesPerSecond;

            if (this.time >= this.count)
            {
                this.time %= this.count; // keeps the rest: setting it to 0 makes the animation slow
            }

            this.Show(this.first + (int)this.time);
        }

        /// <summary>
        /// Hands a picture to the shader.
        /// </summary>
        /// <param name="_Picture">Index in the sheet.</param>
        private void Show(int _Picture)
        {
            if (_Picture == this.shown)
            {
                return;
            }

            this.shown = _Picture;
            this.meshRenderer.SetShaderUserValue((uint)_Picture);
        }

        /// <summary>
        /// Creates the mesh. <br/>
        /// <i>Its bounds are as deep as wide, because the shadow pass turns the card.</i>
        /// </summary>
        /// <returns>A square of 1 unit that stands on its origin.</returns>
        private static Mesh NewQuad() => new()
        {
            name = "Upright Quad",
            vertices = new[] { new Vector3(-0.5f, 0, 0), new Vector3(0.5f, 0, 0), new Vector3(-0.5f, 1, 0), new Vector3(0.5f, 1, 0) },
            uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) },
            triangles = new[] { 0, 2, 1, 1, 2, 3 },
            bounds = new Bounds(new Vector3(0, 0.5f, 0), Vector3.one) // as deep as wide: the shadow pass turns the card
        };
        #endregion
    }
}
