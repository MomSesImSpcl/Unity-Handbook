#if MOMSESIMSPCL_AUDIO
using System;
using UnityEngine;
using UnityEngine.Audio;

namespace MomSesImSpcl.Utilities
{
    /// <summary>
    /// Plays layered loops in step and changes from one <see cref="MusicPart"/> to the next exactly on a bar. <br/>
    /// <i>Needs <c>com.unity.modules.audio</c>.</i>
    /// </summary>
    /// <remarks>
    /// Performance: no allocation after <c>Awake</c>; safe on hot paths. Every frame it looks at each layer once.
    /// </remarks>
    public sealed class Music : MonoBehaviour
    {
        #region Constants
        /// <summary>
        /// Seconds between the call and the sound, so that both sets are ready in time.
        /// </summary>
        private const double LEAD = 0.2;
        /// <summary>
        /// Change of a layer's volume per second.
        /// </summary>
        private const float LAYER_FADE = 1;
        #endregion

        #region Inspector Fields
        [EditorTooltip("Mixer group of the music. Empty: straight to the output.")]
        [SerializeField] private AudioMixerGroup group;
        [EditorTooltip("The most layers that a part has.")]
        [SerializeField, Range(1, 8)] private int layerCount = 4;
        #endregion

        #region Fields
        /// <summary>
        /// Two sets of sources, one after the other: one plays, the next one waits for its bar.
        /// </summary>
        private AudioSource[] sources;
        /// <summary>
        /// The source for <see cref="PlayStinger"/>.
        /// </summary>
        private AudioSource stinger;
        /// <summary>
        /// Volume of each layer now.
        /// </summary>
        private float[] volumes;
        /// <summary>
        /// Volume that each layer moves to.
        /// </summary>
        private float[] targets;
        /// <summary>
        /// The part that plays, or waits for its bar.
        /// </summary>
        private MusicPart part;
        /// <summary>
        /// The part that comes after it, or <see langword="null"/>.
        /// </summary>
        private MusicPart wanted;
        /// <summary>
        /// The set of <see cref="sources"/> that belongs to <see cref="part"/>, 0 or 1.
        /// </summary>
        private int set;
        /// <summary>
        /// When <see cref="part"/> begins, on the clock of <see cref="AudioSettings.dspTime"/>.
        /// </summary>
        private double start;
        /// <summary>
        /// <see cref="AudioSettings.dspTime"/>, smoothed: the original moves in steps of one buffer.
        /// </summary>
        private double clock;
        #endregion

        #region Properties
        /// <summary>
        /// When the newest part begins, on the clock of <see cref="AudioSettings.dspTime"/>.
        /// </summary>
        public double StartTime => this.start;
        /// <summary>
        /// Beats since the part began, smooth enough to move things with. Negative while it still waits for its bar.
        /// </summary>
        public double Beat => this.part == null ? 0 : (this.clock - this.start) / this.part.BeatLength;
        #endregion

        #region Methods
        /// <summary>
        /// Creates the sources. Only the first layer is to be heard.
        /// </summary>
        private void Awake()
        {
            this.sources = new AudioSource[2 * this.layerCount];

            for (var _i = 0; _i < this.sources.Length; _i++)
            {
                this.sources[_i] = this.NewSource(_Loop: true);
            }

            this.stinger = this.NewSource(_Loop: false);
            this.volumes = new float[this.layerCount];
            this.targets = new float[this.layerCount];
            this.volumes[0] = this.targets[0] = 1;
        }

        /// <summary>
        /// Listens for a new output device.
        /// </summary>
        private void OnEnable() => AudioSettings.OnAudioConfigurationChanged += this.Restart;

        /// <summary>
        /// Ends the music.
        /// </summary>
        private void OnDisable()
        {
            AudioSettings.OnAudioConfigurationChanged -= this.Restart;
            this.Restart(false); // sources that were switched off do not go on by themselves
        }

        /// <summary>
        /// Begins the part again. <br/>
        /// <i>After a change of the output device Unity starts the audio system anew, and all scheduled times are void.</i>
        /// </summary>
        /// <param name="_DeviceWasChanged">Not used.</param>
        private void Restart(bool _DeviceWasChanged)
        {
            var _part = this.wanted != null ? this.wanted : this.part;
            this.Stop();
            this.wanted = _part;
        }

        /// <summary>
        /// Adds a source for music.
        /// </summary>
        /// <param name="_Loop">Whether it repeats its clip.</param>
        /// <returns>The source.</returns>
        private AudioSource NewSource(bool _Loop)
        {
            var _source = base.gameObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.loop = _Loop;
            _source.priority = 0; // music is never the voice that is given up
            _source.outputAudioMixerGroup = this.group;
            return _source;
        }

        /// <summary>
        /// Changes to a part on the next bar. <br/>
        /// <i>While a change is already waiting, the last wish comes after it. Nothing happens for the part that plays.</i>
        /// </summary>
        /// <param name="_Part">The part.</param>
        public void Play(MusicPart _Part) => this.wanted = _Part == this.part ? null : _Part;

        /// <summary>
        /// Fades a layer in or out. All layers always run, so it stays in step.
        /// </summary>
        /// <param name="_Layer">Index of the layer in the part.</param>
        /// <param name="_Volume">The new volume, 0 to 1.</param>
        public void SetLayer(int _Layer, float _Volume) => this.targets[_Layer] = _Volume;

        /// <summary>
        /// Plays a short clip on the next beat.
        /// </summary>
        /// <param name="_Clip">The clip.</param>
        public void PlayStinger(AudioClip _Clip)
        {
            var _now = AudioSettings.dspTime;
            this.stinger.clip = _Clip;
            this.stinger.PlayScheduled(this.part == null ? _now : NextLine(this.start, this.part.BeatLength, _now + LEAD / 2));
        }

        /// <summary>
        /// Ends the music at once.
        /// </summary>
        public void Stop()
        {
            foreach (var _source in this.sources)
            {
                _source.Stop();
            }

            this.part = this.wanted = null;
            this.start = 0;
        }

        /// <summary>
        /// Finds the first bar or beat line that is not before a time.
        /// </summary>
        /// <param name="_Start">Time of the first line.</param>
        /// <param name="_Length">Seconds between two lines.</param>
        /// <param name="_Earliest">The time.</param>
        /// <returns>The time of the line.</returns>
        internal static double NextLine(double _Start, double _Length, double _Earliest) => _Start + Math.Ceiling((_Earliest - _Start) / _Length) * _Length;

        /// <summary>
        /// Starts a waiting part, fades the layers and moves the clock.
        /// </summary>
        private void Update()
        {
            var _now = AudioSettings.dspTime; // read once: it can move within a frame

            if (this.wanted != null && _now >= this.start)
            {
                this.Change(_now);
            }

            this.FadeLayers();

            // dspTime moves in steps of one buffer. Run with the frames and pull gently towards it.
            if (!AudioListener.pause)
            {
                this.clock += Time.unscaledDeltaTime;
            }

            var _error = _now - this.clock;
            this.clock += Math.Abs(_error) > 0.1 ? _error : _error * Math.Min(1, 5 * Time.unscaledDeltaTime);
        }

        /// <summary>
        /// Hands over from <see cref="part"/> to <see cref="wanted"/> on the next bar.
        /// </summary>
        /// <param name="_Now">The time on the audio clock.</param>
        private void Change(double _Now)
        {
            var _at = this.part == null ? _Now + LEAD : NextLine(this.start, this.part.BarLength, _Now + LEAD);

            for (var _i = 0; _i < this.layerCount; _i++)
            {
                var _source = this.sources[this.set * this.layerCount + _i];

                if (this.part != null && _source.clip != null)
                {
                    _source.SetScheduledEndTime(_at); // not isPlaying: it can be false in a pause
                }
            }

            this.set = 1 - this.set;

            for (var _i = 0; _i < this.layerCount; _i++)
            {
                var _source = this.sources[this.set * this.layerCount + _i];
                _source.Stop();
                _source.clip = _i < this.wanted.Layers.Length ? this.wanted.Layers[_i] : null;
                _source.volume = this.volumes[_i];

                if (_source.clip != null)
                {
                    _source.PlayScheduled(_at); // one time for all layers: a layer that starts later never gets back in step
                }
            }

            this.part = this.wanted;
            this.wanted = null;
            this.start = _at;
        }

        /// <summary>
        /// Moves the volumes to their targets.
        /// </summary>
        private void FadeLayers()
        {
            for (var _i = 0; _i < this.layerCount; _i++)
            {
                if (this.volumes[_i] == this.targets[_i])
                {
                    continue;
                }

                this.volumes[_i] = Mathf.MoveTowards(this.volumes[_i], this.targets[_i], LAYER_FADE * Time.unscaledDeltaTime);
                this.sources[_i].volume = this.sources[this.layerCount + _i].volume = this.volumes[_i];
            }
        }
        #endregion
    }
}
#endif
