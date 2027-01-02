#if MOMSESIMSPCL_AUDIO
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace MomSesImSpcl.Utilities.Tests
{
    /// <summary>
    /// Edit Mode tests of <see cref="SoundPlayer"/> and <see cref="Music"/>.
    /// </summary>
    internal sealed class SoundTests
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
        /// Creates a player with 4 voices.
        /// </summary>
        /// <returns>The player, with its voices.</returns>
        private SoundPlayer CreatePlayer()
        {
            var _object = new GameObject("Sounds");
            this.created.Add(_object);
            var _player = _object.AddComponent<SoundPlayer>();
            var _serialized = new SerializedObject(_player);
            _serialized.FindProperty("size").intValue = 4;
            _serialized.ApplyModifiedPropertiesWithoutUndo();
            // Edit Mode calls no Awake.
            typeof(SoundPlayer).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(_player, null);
            return _player;
        }

        /// <summary>
        /// Creates a cue that is heard everywhere.
        /// </summary>
        /// <param name="_Clips">Number of clips, each 10 seconds long.</param>
        /// <param name="_MaxVoices">How many may sound at once.</param>
        /// <param name="_WhenFull">What happens then.</param>
        /// <param name="_Cooldown">Seconds until the next start.</param>
        /// <param name="_Priority">0 is the most important.</param>
        /// <returns>The cue.</returns>
        private SoundCue CreateCue(int _Clips, int _MaxVoices = 16, SoundCue.FullRule _WhenFull = SoundCue.FullRule.DropNew, float _Cooldown = 0f, int _Priority = 128)
        {
            var _cue = ScriptableObject.CreateInstance<SoundCue>();
            this.created.Add(_cue);
            var _serialized = new SerializedObject(_cue);
            var _clips = _serialized.FindProperty("clips");
            _clips.arraySize = _Clips;

            for (var _i = 0; _i < _Clips; _i++)
            {
                var _clip = AudioClip.Create("Clip", 80000, 1, 8000, false);
                this.created.Add(_clip);
                _clips.GetArrayElementAtIndex(_i).objectReferenceValue = _clip;
            }

            _serialized.FindProperty("<MaxVoices>k__BackingField").intValue = _MaxVoices;
            _serialized.FindProperty("<WhenFull>k__BackingField").enumValueIndex = (int)_WhenFull;
            _serialized.FindProperty("<Cooldown>k__BackingField").floatValue = _Cooldown;
            _serialized.FindProperty("<Priority>k__BackingField").intValue = _Priority;
            _serialized.FindProperty("<Spatial>k__BackingField").boolValue = false;
            _serialized.ApplyModifiedPropertiesWithoutUndo();
            return _cue;
        }

        /// <summary>
        /// No clip comes twice in a row, and each of the others can come.
        /// </summary>
        [Test]
        public void NextClip_NeverRepeats()
        {
            Assert.AreEqual(0, SoundPlayer.NextClip(0, -1));
            Assert.AreEqual(0, SoundPlayer.NextClip(1, 0), "one clip has to repeat");

            for (var _last = -1; _last < 3; _last++)
            {
                var _seen = new HashSet<int>();

                for (var _i = 0; _i < 200; _i++)
                {
                    _seen.Add(SoundPlayer.NextClip(3, _last));
                }

                var _expected = new HashSet<int> { 0, 1, 2 };
                _expected.Remove(_last);
                CollectionAssert.AreEquivalent(_expected, _seen, $"after clip {_last}");
            }
        }

        /// <summary>
        /// A missing cue and a cue without clips stay silent and take no voice from a running sound.
        /// </summary>
        [Test]
        public void Play_WithoutSound()
        {
            var _player = this.CreatePlayer();
            var _cue = this.CreateCue(1);
            var _running = new SoundPlayer.Handle[4];

            for (var _i = 0; _i < 4; _i++)
            {
                _running[_i] = _player.Play(_cue, Vector3.zero);
            }

            Assert.IsFalse(_player.IsPlaying(_player.Play(null, Vector3.zero)));
            LogAssert.Expect(LogType.Warning, "Sound cue without a clip");
            Assert.IsFalse(_player.IsPlaying(_player.Play(this.CreateCue(0, _Priority: 0), Vector3.zero)));
            Assert.IsFalse(_player.IsPlaying(default), "the default handle");

            foreach (var _handle in _running)
            {
                Assert.IsTrue(_player.IsPlaying(_handle));
            }
        }

        /// <summary>
        /// The same cue has to wait for its cooldown.
        /// </summary>
        [Test]
        public void Play_Cooldown()
        {
            var _player = this.CreatePlayer();
            var _cue = this.CreateCue(1, _Cooldown: 1000f);
            Assert.IsTrue(_player.IsPlaying(_player.Play(_cue, Vector3.zero)));
            Assert.IsFalse(_player.IsPlaying(_player.Play(_cue, Vector3.zero)));
        }

        /// <summary>
        /// The limit of a cue: the new sound stays silent, or the oldest one gives way.
        /// </summary>
        /// <param name="_WhenFull">The rule.</param>
        /// <param name="_FirstPlays">Whether the first sound goes on.</param>
        [TestCase(SoundCue.FullRule.DropNew, true)]
        [TestCase(SoundCue.FullRule.StealOldest, false)]
        public void Play_CueIsFull(SoundCue.FullRule _WhenFull, bool _FirstPlays)
        {
            var _player = this.CreatePlayer();
            var _cue = this.CreateCue(1, 2, _WhenFull);
            var _first = _player.Play(_cue, Vector3.zero);
            var _second = _player.Play(_cue, Vector3.zero);
            var _third = _player.Play(_cue, Vector3.zero);
            Assert.AreEqual(_FirstPlays, _player.IsPlaying(_first));
            Assert.IsTrue(_player.IsPlaying(_second));
            Assert.AreEqual(!_FirstPlays, _player.IsPlaying(_third));
        }

        /// <summary>
        /// All voices in use: only a more important sound gets one.
        /// </summary>
        [Test]
        public void Play_PoolIsFull()
        {
            var _player = this.CreatePlayer();
            var _steps = this.CreateCue(1);
            var _first = _player.Play(_steps, Vector3.zero);

            for (var _i = 0; _i < 3; _i++)
            {
                _player.Play(_steps, Vector3.zero);
            }

            Assert.IsFalse(_player.IsPlaying(_player.Play(this.CreateCue(1, _Priority: 200), Vector3.zero)), "less important");
            Assert.IsTrue(_player.IsPlaying(_first));
            Assert.IsTrue(_player.IsPlaying(_player.Play(this.CreateCue(1, _Priority: 10), Vector3.zero)), "more important");
        }

        /// <summary>
        /// A handle ends with its sound and never reaches the next sound on the same voice.
        /// </summary>
        [Test]
        public void Stop_EndsOnlyItsOwnSound()
        {
            var _player = this.CreatePlayer();
            var _cue = this.CreateCue(1, 1, SoundCue.FullRule.StealOldest);
            var _old = _player.Play(_cue, Vector3.zero);
            _player.Stop(_old);
            Assert.IsFalse(_player.IsPlaying(_old));

            var _handles = new List<SoundPlayer.Handle>();
            var _others = this.CreateCue(1);

            for (var _i = 0; _i < 3; _i++)
            {
                _handles.Add(_player.Play(_others, Vector3.zero));
            }

            _player.Stop(_old);

            foreach (var _handle in _handles)
            {
                Assert.IsTrue(_player.IsPlaying(_handle));
            }
        }

        /// <summary>
        /// The first line that is not before the time.
        /// </summary>
        /// <param name="_Start">Time of the first line.</param>
        /// <param name="_Length">Seconds between two lines.</param>
        /// <param name="_Earliest">The time.</param>
        /// <param name="_Expected">Time of the line.</param>
        [TestCase(10, 2, 10.1, 12)]
        [TestCase(10, 2, 12, 12)]
        [TestCase(10, 2, 15.9, 16)]
        [TestCase(10, 2, 10, 10)]
        [TestCase(10, 2, 5, 6)]
        public void NextLine(double _Start, double _Length, double _Earliest, double _Expected)
        {
            Assert.AreEqual(_Expected, Music.NextLine(_Start, _Length, _Earliest), 1e-9);
        }

        /// <summary>
        /// Length of beat and bar.
        /// </summary>
        [Test]
        public void MusicPart_Lengths()
        {
            var _part = ScriptableObject.CreateInstance<MusicPart>();
            this.created.Add(_part);
            Assert.AreEqual(0.5, _part.BeatLength, 1e-9, "120 beats per minute");
            Assert.AreEqual(2, _part.BarLength, 1e-9, "4 beats");
        }
        #endregion
    }
}
#endif
