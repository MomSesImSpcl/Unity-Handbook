using UnityEngine;

namespace MomSesImSpcl.Utilities
{
    /// <summary>
    /// Moves one lamp: flicker (fire, broken tube), a brightness curve (flash, pulse, alarm) and rotation (beacon). The parts multiply. <br/>
    /// The <see cref="Light.intensity"/> set in the Inspector stays the average and comes back when the component is disabled. <br/>
    /// <i>Another script may change that intensity at any time, for example a day and night cycle: the new value becomes the average.</i>
    /// </summary>
    /// <remarks>
    /// Performance: no allocation; safe on hot paths. Every lamp has an <c>Update</c> of its own.
    /// </remarks>
    [RequireComponent(typeof(Light))]
    public sealed class LightMotion : MonoBehaviour
    {
        #region Inspector Fields
        [EditorTooltip("Share of the brightness that flickers. Torch 0.15, candle 0.08, broken tube 0.6.")]
        [SerializeField, Range(0f, 1f)] private float flicker = 0.15f;
        [EditorTooltip("Slow flickers per second; a faster one is added on top. Fire 2 to 4, broken tube 8.")]
        [SerializeField, Min(0f)] private float speed = 3f;
        [EditorTooltip("Meters the flame wanders, which makes its shadows move. Torch 0.02. 0 when the shadows shake too much.")]
        [SerializeField, Min(0f)] private float sway = 0f;
        [EditorTooltip("Brightness over one pass, 1 = the intensity of the light. Both axes run from 0 to 1.")]
        [SerializeField] private AnimationCurve curve = AnimationCurve.Constant(0f, 1f, 1f);
        [EditorTooltip("Length of one pass of the curve.")]
        [SerializeField, Min(0.01f)] private float seconds = 1f;
        [EditorTooltip("Off: the light is dark until Play is called, then runs the curve once.")]
        [SerializeField] private bool loop = true;
        [EditorTooltip("Degrees per second around the world's up axis. Beacon 180.")]
        [SerializeField] private float turn = 0f;
        #endregion

        #region Fields
        /// <summary>
        /// The lamp that is moved.
        /// </summary>
        private Light lamp;
        /// <summary>
        /// Average brightness: from the Inspector, or what another script has set since.
        /// </summary>
        private float intensity;
        /// <summary>
        /// Brightness that this component set last. A different one comes from another script.
        /// </summary>
        private float written;
        /// <summary>
        /// Resting place of the flame.
        /// </summary>
        private Vector3 place;
        /// <summary>
        /// Shifts the noise, so that neighboring lamps do not flicker together.
        /// </summary>
        private float seed;
        /// <summary>
        /// Time since the start of the curve, in seconds.
        /// </summary>
        private float time;
        #endregion

        #region Methods
        /// <summary>
        /// Starts the curve again, for example for the next lightning strike.
        /// </summary>
        public void Play() => this.time = 0f;

        /// <summary>
        /// Remembers the values from the Inspector.
        /// </summary>
        private void OnEnable()
        {
            this.lamp = base.GetComponent<Light>();
            this.intensity = this.written = this.lamp.intensity;
            this.place = base.transform.localPosition;
            this.seed = Random.value * 100f;
            this.time = this.loop ? 0f : this.seconds;
        }

        /// <summary>
        /// Gives average brightness and place back.
        /// </summary>
        private void OnDisable()
        {
            if (this.lamp.intensity == this.written)
            {
                this.lamp.intensity = this.intensity;
            }

            base.transform.localPosition = this.place;
        }

        /// <summary>
        /// Sets brightness, place and direction of this frame, after the scripts that set the average in Update.
        /// </summary>
        private void LateUpdate()
        {
            // shortcut: a 0 set while the curve is dark too is not seen; then set the intensity again in a later frame.
            if (this.lamp.intensity != this.written)
            {
                this.intensity = this.lamp.intensity;
            }

            this.time += Time.deltaTime;
            var _pass = this.loop ? Mathf.Repeat(this.time / this.seconds, 1f) : this.time / this.seconds;
            var _level = _pass < 1f ? this.curve.Evaluate(_pass) : 0f;
            var _t = Time.time * this.speed;
            var _noise = 0.7f * Mathf.PerlinNoise1D(this.seed + _t) + 0.3f * Mathf.PerlinNoise1D(this.seed + 50f + _t * 2.7f);
            this.lamp.intensity = Mathf.Max(0f, this.intensity * _level * (1f + this.flicker * (_noise * 2f - 1f)));
            this.written = this.lamp.intensity;

            if (this.sway > 0f)
            {
                base.transform.localPosition = this.place + new Vector3(Mathf.PerlinNoise1D(this.seed + 20f + _t) - 0.5f, 0f, Mathf.PerlinNoise1D(this.seed + 30f + _t) - 0.5f) * (2f * this.sway);
            }

            if (this.turn != 0f)
            {
                base.transform.Rotate(0f, this.turn * Time.deltaTime, 0f, Space.World);
            }
        }
        #endregion
    }
}
