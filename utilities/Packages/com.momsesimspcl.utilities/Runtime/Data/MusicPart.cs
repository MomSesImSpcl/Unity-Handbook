#if MOMSESIMSPCL_AUDIO
using System;
using UnityEngine;

namespace MomSesImSpcl.Utilities
{
    /// <summary>
    /// One looping part of a piece for <see cref="Music"/>. <br/>
    /// All layers have the same length and sample rate, a whole number of bars. <br/>
    /// <i>Needs <c>com.unity.modules.audio</c>.</i>
    /// </summary>
    /// <remarks>
    /// Performance: no allocation; safe on hot paths.
    /// </remarks>
    [CreateAssetMenu(menuName = "Audio/Music Part")]
    public sealed class MusicPart : ScriptableObject
    {
        #region Inspector Fields
        [EditorTooltip("Loops that play together. All have the same length and sample rate, a whole number of bars.")]
        [SerializeField] private AudioClip[] layers;
        [EditorTooltip("Tempo of the recording.")]
        [SerializeField, Min(1)] private double beatsPerMinute = 120;
        [EditorTooltip("Beats in one bar: 4 in 4/4, 3 in 3/4.")]
        [SerializeField, Min(1)] private int beatsPerBar = 4;
        #endregion

        #region Properties
        /// <summary>
        /// The loops that play together.
        /// </summary>
        public ReadOnlySpan<AudioClip> Layers => this.layers;
        /// <summary>
        /// Length of a beat in seconds.
        /// </summary>
        public double BeatLength => 60 / this.beatsPerMinute;
        /// <summary>
        /// Length of a bar in seconds.
        /// </summary>
        public double BarLength => this.BeatLength * this.beatsPerBar;
        #endregion
    }
}
#endif
