#if MOMSESIMSPCL_AUDIO
using System;
using UnityEngine;
using UnityEngine.Audio;

namespace MomSesImSpcl.Utilities
{
    /// <summary>
    /// Settings of one sound for <see cref="SoundPlayer"/>. <br/>
    /// What plays now is known only to the player: an asset is shared and keeps changes after Play mode. <br/>
    /// <i>Needs <c>com.unity.modules.audio</c>.</i>
    /// </summary>
    /// <remarks>
    /// Performance: no allocation; safe on hot paths.
    /// </remarks>
    [CreateAssetMenu(menuName = "Audio/Sound Cue")]
    public sealed class SoundCue : ScriptableObject
    {
        #region Types
        /// <summary>
        /// What happens to a new sound when <see cref="MaxVoices"/> of the cue are in use.
        /// </summary>
        public enum FullRule
        {
            /// <summary>
            /// The oldest one gives way: shots, steps.
            /// </summary>
            StealOldest,
            /// <summary>
            /// The quietest one gives way if the new one is louder: hits all around.
            /// </summary>
            StealQuietest,
            /// <summary>
            /// The new one stays silent: voices, screams.
            /// </summary>
            DropNew
        }
        #endregion

        #region Inspector Fields
        [EditorTooltip("One of them is chosen at random, never the same twice in a row.")]
        [SerializeField] private AudioClip[] clips;
        /// <summary>
        /// Volume before the spread, 0 to 1.
        /// </summary>
        [field: EditorTooltip("Volume before the spread.")]
        [field: SerializeField, Range(0, 1)] public float Volume { get; private set; } = 1;
        /// <summary>
        /// How much quieter a start can be, in dB.
        /// </summary>
        [field: EditorTooltip("Random, in dB, only downwards: AudioSource.volume ends at 1.")]
        [field: SerializeField, Range(0, 6)] public float VolumeSpread { get; private set; } = 2;
        /// <summary>
        /// How far the pitch of a start can lie above or below, in semitones.
        /// </summary>
        [field: EditorTooltip("Random, in semitones up and down.")]
        [field: SerializeField, Range(0, 12)] public float PitchSpread { get; private set; } = 1;
        /// <summary>
        /// Seconds until the same cue may start again.
        /// </summary>
        [field: EditorTooltip("Seconds until the same cue may start again.")]
        [field: SerializeField, Min(0)] public float Cooldown { get; private set; } = 0.05f;
        /// <summary>
        /// How many of this cue may sound at once.
        /// </summary>
        [field: EditorTooltip("How many of this cue may sound at once.")]
        [field: SerializeField, Range(1, 16)] public int MaxVoices { get; private set; } = 4;
        /// <summary>
        /// What happens when <see cref="MaxVoices"/> are in use.
        /// </summary>
        [field: EditorTooltip("What happens at Max Voices.")]
        [field: SerializeField] public FullRule WhenFull { get; private set; }
        /// <summary>
        /// Importance in the pool, as in <see cref="AudioSource.priority"/>: 0 is the most important.
        /// </summary>
        [field: EditorTooltip("0 is the most important, as in AudioSource.")]
        [field: SerializeField, Range(0, 256)] public int Priority { get; private set; } = 128;
        /// <summary>
        /// Heard from its place in the world; false for menus and a voice in the head.
        /// </summary>
        [field: EditorTooltip("Heard from its place in the world. Off: menu, voice in the head.")]
        [field: SerializeField] public bool Spatial { get; private set; } = true;
        /// <summary>
        /// Full volume up to here, in meters.
        /// </summary>
        [field: EditorTooltip("Full volume up to here, in meters.")]
        [field: SerializeField, Min(0.1f)] public float MinDistance { get; private set; } = 2;
        /// <summary>
        /// Silent from here on, in meters.
        /// </summary>
        [field: EditorTooltip("Silent from here on, in meters.")]
        [field: SerializeField, Min(0.2f)] public float MaxDistance { get; private set; } = 40;
        /// <summary>
        /// Plays until it is stopped with its handle.
        /// </summary>
        [field: EditorTooltip("Plays until it is stopped with its handle.")]
        [field: SerializeField] public bool Loop { get; private set; }
        /// <summary>
        /// Also heard while <see cref="AudioListener.pause"/> is on.
        /// </summary>
        [field: EditorTooltip("Menu sounds: also heard while AudioListener.pause is on.")]
        [field: SerializeField] public bool PlaysInPause { get; private set; }
        /// <summary>
        /// Mixer group, or <see langword="null"/>.
        /// </summary>
        [field: EditorTooltip("Mixer group of the sound. Empty: straight to the output.")]
        [field: SerializeField] public AudioMixerGroup Group { get; private set; }
        #endregion

        #region Properties
        /// <summary>
        /// The clips to choose from.
        /// </summary>
        public ReadOnlySpan<AudioClip> Clips => this.clips;
        #endregion
    }
}
#endif
