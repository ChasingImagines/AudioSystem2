using System.Collections.Generic;
using UnityEngine;

namespace Yasin.AudioSystem2
{
    /// <summary>
    /// A sound that can be played from anywhere. The code decides when and where, the asset decides how it sounds.
    /// </summary>
    public sealed class Sound : ScriptableObject
    {
        [SerializeField, HideInInspector] internal SoundGroup group;

        [SerializeField, Tooltip("One is picked at random each time, never the same twice in a row.")]
        internal List<AudioClip> clips = new List<AudioClip>();

        [SerializeField, Range(0f, 1f)] internal float volume = 1f;

        [SerializeField, Tooltip("A random pitch between the two values. 1 is the original.")]
        internal Vector2 pitch = Vector2.one;

        [SerializeField, Tooltip("Repeat until stopped.")]
        internal bool loop;

        [SerializeField] internal SoundOverrides overrides;
        [SerializeField] internal SoundSettings settings = SoundSettings.Default;

        internal float Range => Pick(SoundOverrides.Range).range;
        internal float Cooldown => Pick(SoundOverrides.Cooldown).cooldown;
        internal int Limit => Pick(SoundOverrides.Limit).limit;
        internal float Volume => group != null ? volume * group.volume : volume;

        /// <summary>Plays without a position, equally loud everywhere. Use it for menus and the player's own feedback.</summary>
        public Playback Play() => SoundPlayer.Play(this, null, null);

        /// <summary>Plays at a position in the world.</summary>
        public Playback Play(Vector3 position) => SoundPlayer.Play(this, position, null);

        /// <summary>
        /// Plays at an object and moves with it. If the object is destroyed or deactivated, a looping sound fades out
        /// and any other sound finishes where it is.
        /// </summary>
        public Playback Play(Transform target) => target != null
            ? SoundPlayer.Play(this, target.position, target)
            : throw new System.ArgumentNullException(nameof(target));

        /// <summary>Stops every sound except music, for example when returning to the main menu.</summary>
        public static void StopAll(float fade = 0f) => SoundPlayer.StopSounds(fade);

        private SoundSettings Pick(SoundOverrides setting) =>
            group == null || (overrides & setting) != 0 ? settings : group.settings;

        private void OnValidate()
        {
            pitch.x = Mathf.Clamp(pitch.x, 0.1f, 3f);
            pitch.y = Mathf.Clamp(pitch.y, pitch.x, 3f);
        }
    }
}
