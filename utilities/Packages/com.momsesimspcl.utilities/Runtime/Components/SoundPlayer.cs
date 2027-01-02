#if MOMSESIMSPCL_AUDIO
using System.Collections.Generic;
using UnityEngine;

namespace MomSesImSpcl.Utilities
{
    /// <summary>
    /// Plays <see cref="SoundCue"/>s on a fixed set of <see cref="AudioSource"/>s: cooldown, range, voices per cue, and which sound gives way when all voices are in use. <br/>
    /// One component in the first scene. A listener in another scene hands itself over through <see cref="Listener"/>. <br/>
    /// <i>Made for short sounds. A loop can lose its voice to a more important sound and does not come back. Needs <c>com.unity.modules.audio</c>.</i>
    /// </summary>
    /// <remarks>
    /// Performance: no allocation after the first start of each cue; safe on hot paths. A start and a frame each look at all voices, at most 64.
    /// </remarks>
    public sealed class SoundPlayer : MonoBehaviour
    {
        #region Types
        /// <summary>
        /// One started sound. The default value, and a handle whose sound has ended, do nothing.
        /// </summary>
        public readonly struct Handle
        {
            #region Fields
            /// <summary>
            /// Index of the voice.
            /// </summary>
            internal readonly int Voice;
            /// <summary>
            /// Number of the sound on that voice, which tells an old handle from the current one.
            /// </summary>
            internal readonly int Generation;
            #endregion

            #region Constructors
            /// <summary>
            /// Creates the handle of a started sound.
            /// </summary>
            /// <param name="_Voice">Index of the voice.</param>
            /// <param name="_Generation">Number of the sound on that voice.</param>
            internal Handle(int _Voice, int _Generation)
            {
                this.Voice = _Voice;
                this.Generation = _Generation;
            }
            #endregion
        }

        /// <summary>
        /// What one <see cref="AudioSource"/> plays now.
        /// </summary>
        private struct Voice
        {
            #region Fields
            /// <summary>
            /// The cue, or <see langword="null"/> while the sound fades out: then it counts for no cue any more.
            /// </summary>
            public SoundCue Cue;
            /// <summary>
            /// The object that the sound follows, or <see langword="null"/>.
            /// </summary>
            public Transform Follow;
            /// <summary>
            /// Last place of the sound.
            /// </summary>
            public Vector3 Position;
            /// <summary>
            /// When the sound ends, on the clock of <see cref="Now"/>.
            /// </summary>
            public double End;
            /// <summary>
            /// Running number of the start. Several starts can fall into one audio buffer and have the same time.
            /// </summary>
            public long Order;
            /// <summary>
            /// Volume of the cue.
            /// </summary>
            public float Volume;
            /// <summary>
            /// Priority of the cue; 0 is the most important.
            /// </summary>
            public int Priority;
            /// <summary>
            /// A new number for every sound, so that old handles miss.
            /// </summary>
            public int Generation;
            /// <summary>
            /// Goes on while <see cref="AudioListener.pause"/> is on.
            /// </summary>
            public bool PlaysInPause;
            /// <summary>
            /// Turned down, and waits for its stop.
            /// </summary>
            public bool Fading;
            #endregion
        }

        /// <summary>
        /// What the player remembers about a cue.
        /// </summary>
        private sealed class CueState
        {
            #region Fields
            /// <summary>
            /// When the cooldown ends.
            /// </summary>
            public double NextStart;
            /// <summary>
            /// Index of the clip that was played last; <c>-1</c> before the first.
            /// </summary>
            public int LastClip = -1;
            #endregion
        }
        #endregion

        #region Constants
        /// <summary>
        /// Seconds that the mixer may need to begin: one or two buffers.
        /// </summary>
        private const double START_DELAY = 0.05;
        /// <summary>
        /// Seconds between turning a sound down and stopping it.
        /// </summary>
        private const double FADE_TIME = 0.05;
        #endregion

        #region Inspector Fields
        [EditorTooltip("The AudioListener. In another scene: leave empty, it sets Listener.")]
        [SerializeField] private Transform listener;
        [EditorTooltip("Real Voices of the project (32) minus what music and other sources need.")]
        [SerializeField, Range(4, 64)] private int size = 28;
        #endregion

        #region Fields
        /// <summary>
        /// The memory of every cue that was played.
        /// </summary>
        private readonly Dictionary<SoundCue, CueState> states = new();
        /// <summary>
        /// One source per voice.
        /// </summary>
        private AudioSource[] sources;
        /// <summary>
        /// The transforms of <see cref="sources"/>.
        /// </summary>
        private Transform[] places;
        /// <summary>
        /// What each of <see cref="sources"/> plays.
        /// </summary>
        private Voice[] voices;
        /// <summary>
        /// The audio clock. It stands still while <see cref="AudioListener.pause"/> is on, like the sounds.
        /// </summary>
        private double dspNow;
        /// <summary>
        /// The clock for sounds that go on in a pause.
        /// </summary>
        private double realNow;
        /// <summary>
        /// Number of sounds started so far.
        /// </summary>
        private long started;
        /// <summary>
        /// Last place of the listener.
        /// </summary>
        private Vector3 ear;
        #endregion

        #region Properties
        /// <summary>
        /// Takes over a listener that lives in another scene: it hands itself over in <c>OnEnable</c>.
        /// </summary>
        public Transform Listener { set => this.listener = value; }
        #endregion

        #region Methods
        /// <summary>
        /// Creates the voices.
        /// </summary>
        private void Awake()
        {
            this.sources = new AudioSource[this.size];
            this.places = new Transform[this.size];
            this.voices = new Voice[this.size];

            for (var _i = 0; _i < this.size; _i++)
            {
                var _source = new GameObject("Voice").AddComponent<AudioSource>();
                _source.playOnAwake = false;
                _source.dopplerLevel = 0; // a voice jumps to its next place: that is no speed
                _source.rolloffMode = AudioRolloffMode.Linear;
                this.sources[_i] = _source;
                this.places[_i] = _source.transform;
                this.places[_i].SetParent(base.transform, false);
            }
        }

        /// <summary>
        /// Listens for a new output device.
        /// </summary>
        private void OnEnable() => AudioSettings.OnAudioConfigurationChanged += this.Clear;

        /// <summary>
        /// Ends all sounds: sources that were switched off do not go on by themselves.
        /// </summary>
        private void OnDisable()
        {
            AudioSettings.OnAudioConfigurationChanged -= this.Clear;
            this.Clear(false); // sources that were switched off do not go on by themselves
        }

        /// <summary>
        /// Ends all sounds and forgets all times. <br/>
        /// <i>After a change of the output device Unity starts the audio system anew, and end times of the old clock would block voices and cues.</i>
        /// </summary>
        /// <param name="_DeviceWasChanged">Not used.</param>
        private void Clear(bool _DeviceWasChanged)
        {
            this.states.Clear();

            for (var _i = 0; _i < this.size; _i++)
            {
                this.sources[_i].Stop();
                this.voices[_i] = new Voice { Generation = this.voices[_i].Generation + 1 };
            }
        }

        /// <summary>
        /// Starts a cue.
        /// </summary>
        /// <param name="_Cue">The cue. Without one nothing happens: a sound that nobody has assigned must not stop the game.</param>
        /// <param name="_Position">Place of the sound in the world.</param>
        /// <param name="_Follow">An object that the sound follows. When it is destroyed, a loop stops and any other sound ends where it was. <br/> <i>An object that is only switched off has to call <see cref="Stop"/> itself.</i></param>
        /// <returns>The handle of the sound. It does nothing if the cue has to stay silent.</returns>
        public Handle Play(SoundCue _Cue, Vector3 _Position, Transform _Follow = null)
        {
            if (_Cue == null)
            {
                return default; // a sound that nobody has assigned must not stop the game
            }

            this.ReadClocks();

            if (this.listener != null)
            {
                this.ear = this.listener.position;
            }

            if (!this.states.TryGetValue(_Cue, out var _state))
            {
                this.states.Add(_Cue, _state = new CueState());
            }

            if (this.Now(_Cue.PlaysInPause) < _state.NextStart)
            {
                return default;
            }

            var _loudness = this.Loudness(_Cue, _Cue.Volume, _Position);

            if (_loudness <= 0 && !_Cue.Loop)
            {
                return default;
            }

            var _next = NextClip(_Cue.Clips.Length, _state.LastClip);
            var _clip = _Cue.Clips.Length > 0 ? _Cue.Clips[_next] : null;

            if (_clip == null) // before FindVoice, which silences another sound to make room
            {
                _state.NextStart = this.Now(_Cue.PlaysInPause) + _Cue.Cooldown;
                _state.LastClip = _next;
                Debug.LogWarning("Sound cue without a clip", _Cue);
                return default;
            }

            var _voice = this.FindVoice(_Cue, _loudness);

            if (_voice < 0)
            {
                return default;
            }

            _state.NextStart = this.Now(_Cue.PlaysInPause) + _Cue.Cooldown;
            _state.LastClip = _next;
            return this.Begin(_voice, _Cue, _clip, _Position, _Follow);
        }

        /// <summary>
        /// Tells whether a sound is still to be heard.
        /// </summary>
        /// <param name="_Handle">The handle from <see cref="Play"/>.</param>
        /// <returns>True until the sound ends, is stopped or gives way to another one.</returns>
        public bool IsPlaying(Handle _Handle) => this.TryGetSource(_Handle, out _);

        /// <summary>
        /// Gives access to the source of a running sound: for its volume at any time, for its pitch only with loops, because the end of other sounds is computed at their start. <br/>
        /// <b>Do not keep the source: it plays something else later.</b>
        /// </summary>
        /// <param name="_Handle">The handle from <see cref="Play"/>.</param>
        /// <param name="_Source">The source, or <see langword="null"/> if the sound has ended.</param>
        /// <returns>True if the sound still runs.</returns>
        public bool TryGetSource(Handle _Handle, out AudioSource _Source)
        {
            this.ReadClocks();
            ref Voice _v = ref this.voices[_Handle.Voice];
            var _plays = _v.Generation == _Handle.Generation && !this.Ended(_v);
            _Source = _plays ? this.sources[_Handle.Voice] : null;
            return _plays;
        }

        /// <summary>
        /// Ends a sound without a click.
        /// </summary>
        /// <param name="_Handle">The handle from <see cref="Play"/>.</param>
        public void Stop(Handle _Handle)
        {
            if (this.IsPlaying(_Handle))
            {
                this.FadeOut(_Handle.Voice);
            }
        }

        /// <summary>
        /// Draws a clip that is not the last one again.
        /// </summary>
        /// <param name="_Count">Number of clips.</param>
        /// <param name="_Last">Index of the last clip, or <c>-1</c>.</param>
        /// <returns>The index of the next clip; 0 if there is no choice.</returns>
        internal static int NextClip(int _Count, int _Last)
        {
            if (_Count < 2)
            {
                return 0;
            }

            if (_Last < 0)
            {
                return Random.Range(0, _Count);
            }

            var _i = Random.Range(0, _Count - 1);
            return _i < _Last ? _i : _i + 1;
        }

        /// <summary>
        /// Starts a clip on a voice.
        /// </summary>
        /// <param name="_Voice">Index of the voice.</param>
        /// <param name="_Cue">The cue.</param>
        /// <param name="_Clip">The chosen clip.</param>
        /// <param name="_Position">Place of the sound in the world.</param>
        /// <param name="_Follow">The object to follow, or <see langword="null"/>.</param>
        /// <returns>The handle of the sound.</returns>
        private Handle Begin(int _Voice, SoundCue _Cue, AudioClip _Clip, Vector3 _Position, Transform _Follow)
        {
            var _now = this.Now(_Cue.PlaysInPause);
            var _pitch = Mathf.Pow(2, Random.Range(-_Cue.PitchSpread, _Cue.PitchSpread) / 12);

            var _source = this.sources[_Voice];
            _source.Stop();
            _source.clip = _Clip;
            _source.volume = _Cue.Volume * Mathf.Pow(10, Random.Range(-_Cue.VolumeSpread, 0) / 20);
            _source.pitch = _pitch;
            _source.loop = _Cue.Loop;
            _source.priority = _Cue.Priority;
            _source.spatialBlend = _Cue.Spatial ? 1 : 0;
            _source.minDistance = _Cue.MinDistance;
            _source.maxDistance = _Cue.MaxDistance;
            _source.outputAudioMixerGroup = _Cue.Group;
            _source.ignoreListenerPause = _Cue.PlaysInPause;
            this.places[_Voice].position = _Position;
            _source.Play();

            ref Voice _v = ref this.voices[_Voice];
            var _generation = _v.Generation + 1;
            _v = new Voice
            {
                Cue = _Cue, Follow = _Follow, Position = _Position, Volume = _Cue.Volume, Priority = _Cue.Priority, PlaysInPause = _Cue.PlaysInPause,
                Generation = _generation, Order = this.started++,
                End = _Cue.Loop ? double.PositiveInfinity : _now + START_DELAY + (double)_Clip.samples / _Clip.frequency / _pitch
            };
            return new Handle(_Voice, _generation);
        }

        /// <summary>
        /// Finds the voice for a new sound. Makes room in the cue first, then in the pool.
        /// </summary>
        /// <param name="_Cue">The cue that wants to start.</param>
        /// <param name="_Loudness">How loud it would arrive at the listener.</param>
        /// <returns>The index of the voice, or <c>-1</c> if the sound has to stay silent.</returns>
        private int FindVoice(SoundCue _Cue, float _Loudness)
        {
            int _free = -1, _same = 0, _oldest = -1, _quietest = -1, _weakest = -1;

            for (var _i = 0; _i < this.voices.Length; _i++)
            {
                ref Voice _v = ref this.voices[_i];

                if (this.Ended(_v))
                {
                    _free = _i;
                    continue;
                }

                if (_weakest < 0 || this.Weaker(_v, this.voices[_weakest]))
                {
                    _weakest = _i;
                }

                if (!ReferenceEquals(_v.Cue, _Cue))
                {
                    continue;
                }

                _same++;

                if (_oldest < 0 || _v.Order < this.voices[_oldest].Order)
                {
                    _oldest = _i;
                }

                if (_quietest < 0 || this.Loudness(_v) < this.Loudness(this.voices[_quietest]))
                {
                    _quietest = _i;
                }
            }

            var _victim = -1;

            if (_same >= _Cue.MaxVoices)
            {
                if (_Cue.WhenFull == SoundCue.FullRule.DropNew)
                {
                    return -1;
                }

                if (_Cue.WhenFull == SoundCue.FullRule.StealQuietest && this.Loudness(this.voices[_quietest]) >= _Loudness)
                {
                    return -1;
                }

                _victim = _Cue.WhenFull == SoundCue.FullRule.StealOldest ? _oldest : _quietest;
            }
            else if (_free < 0)
            {
                ref Voice _w = ref this.voices[_weakest];

                if (_w.Priority < _Cue.Priority || _w.Priority == _Cue.Priority && this.Loudness(_w) >= _Loudness)
                {
                    return -1;
                }

                _victim = _weakest;
            }

            if (_free < 0)
            {
                return _victim; // cut hard: only when no voice is spare
            }

            if (_victim >= 0)
            {
                this.FadeOut(_victim);
            }

            return _free;
        }

        /// <summary>
        /// Turns a voice down now; <see cref="LateUpdate"/> stops it a little later. <br/>
        /// <i>The mixer ramps the volume, but a stop in the middle of a wave clicks.</i>
        /// </summary>
        /// <param name="_Voice">Index of the voice.</param>
        private void FadeOut(int _Voice)
        {
            this.sources[_Voice].volume = 0;
            ref Voice _v = ref this.voices[_Voice];
            _v.Cue = null;
            _v.Follow = null;
            _v.Volume = 0;
            _v.Priority = int.MaxValue;
            _v.Generation++;
            _v.Fading = true;
            _v.End = this.Now(_v.PlaysInPause) + FADE_TIME;
        }

        /// <summary>
        /// Moves the sounds after the objects have moved, and stops the ones that were turned down.
        /// </summary>
        private void LateUpdate()
        {
            this.ReadClocks();

            for (var _i = 0; _i < this.voices.Length; _i++)
            {
                ref Voice _v = ref this.voices[_i];

                if (this.Ended(_v))
                {
                    if (_v.Fading)
                    {
                        this.sources[_i].Stop();
                        _v.Fading = false;
                    }

                    continue;
                }

                if (ReferenceEquals(_v.Follow, null))
                {
                    continue;
                }

                if (_v.Follow != null)
                {
                    this.places[_i].position = _v.Position = _v.Follow.position;
                }
                else if (_v.Cue.Loop)
                {
                    this.FadeOut(_i); // the emitter is gone: nobody else would stop the loop
                }
                else
                {
                    _v.Follow = null; // a one-shot ends where it was
                }
            }
        }

        /// <summary>
        /// Reads both clocks once, so that all comparisons of a call use the same time.
        /// </summary>
        private void ReadClocks()
        {
            this.dspNow = AudioSettings.dspTime;
            this.realNow = Time.unscaledTimeAsDouble;
        }

        /// <summary>
        /// The time for a sound.
        /// </summary>
        /// <param name="_PlaysInPause">Whether the sound goes on in a pause.</param>
        /// <returns>Seconds on the matching clock.</returns>
        private double Now(bool _PlaysInPause) => _PlaysInPause ? this.realNow : this.dspNow;

        /// <summary>
        /// Tells whether a voice is free.
        /// </summary>
        /// <param name="_V">The voice.</param>
        /// <returns>True if its sound has ended.</returns>
        private bool Ended(in Voice _V) => this.Now(_V.PlaysInPause) >= _V.End;

        /// <summary>
        /// Compares two voices by priority, then by loudness.
        /// </summary>
        /// <param name="_A">The first voice.</param>
        /// <param name="_B">The second voice.</param>
        /// <returns>True if the first one gives way before the second.</returns>
        private bool Weaker(in Voice _A, in Voice _B) => _A.Priority != _B.Priority ? _A.Priority > _B.Priority : this.Loudness(_A) < this.Loudness(_B);

        /// <summary>
        /// How loud a voice arrives at the listener.
        /// </summary>
        /// <param name="_V">The voice.</param>
        /// <returns>0 to 1.</returns>
        private float Loudness(in Voice _V) => _V.Fading ? 0 : this.Loudness(_V.Cue, _V.Volume, _V.Position);

        /// <summary>
        /// How loud a sound would arrive at the listener, with the linear rolloff of the sources: full up to the minimum distance, 0 from the maximum distance on.
        /// </summary>
        /// <param name="_Cue">The cue.</param>
        /// <param name="_Volume">Its volume.</param>
        /// <param name="_Position">Place of the sound in the world.</param>
        /// <returns>0 to 1.</returns>
        private float Loudness(SoundCue _Cue, float _Volume, Vector3 _Position) =>
            _Cue.Spatial ? _Volume * Mathf.InverseLerp(_Cue.MaxDistance, _Cue.MinDistance, Vector3.Distance(_Position, this.ear)) : _Volume;
        #endregion
    }
}
#endif
