using UnityEngine;

namespace Yasin.AudioSystem2
{
    /// <summary>
    /// Volumes for an options menu, from 0 to 1. They follow the way loudness is heard, so a slider can be connected directly.
    /// They are not saved between sessions.
    /// </summary>
    public static class AudioVolume
    {
        private static float s_effects = 1f;
        private static float s_music = 1f;

        /// <summary>Everything, including audio that does not come from this package.</summary>
        public static float Master
        {
            get => Mathf.Sqrt(AudioListener.volume);
            set => AudioListener.volume = ToGain(value);
        }

        public static float Effects
        {
            get => s_effects;
            set => s_effects = Mathf.Clamp01(value);
        }

        public static float Music
        {
            get => s_music;
            set => s_music = Mathf.Clamp01(value);
        }

        /// <summary>Converts a slider position to a source volume.</summary>
        internal static float ToGain(float slider)
        {
            float clamped = Mathf.Clamp01(slider);
            return clamped * clamped;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            s_effects = 1f;
            s_music = 1f;
            AudioListener.volume = 1f;
        }
    }
}
