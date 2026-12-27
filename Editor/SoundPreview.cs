using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Yasin.AudioSystem2.Editor
{
    /// <summary>Plays clips in the Editor without entering play mode, at their original volume and pitch.</summary>
    internal static class SoundPreview
    {
        // Unity has no public API for this. The Inspector of an audio clip uses the same methods.
        private static readonly Type s_audioUtil = typeof(AudioImporter).Assembly.GetType("UnityEditor.AudioUtil");
        private static readonly MethodInfo s_play = s_audioUtil?.GetMethod("PlayPreviewClip",
            BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(AudioClip), typeof(int), typeof(bool) }, null);
        private static readonly MethodInfo s_stop = s_audioUtil?.GetMethod("StopAllPreviewClips", BindingFlags.Static | BindingFlags.Public);

        public static bool IsSupported => s_play != null && s_stop != null;

        public static bool CanPlay(Sound sound) => IsSupported && sound != null && sound.clips.Any(clip => clip != null);

        /// <summary>Plays one of the clips at random.</summary>
        public static void Play(Sound sound)
        {
            if (!CanPlay(sound))
                return;

            AudioClip[] clips = sound.clips.Where(clip => clip != null).ToArray();
            Stop();
            s_play.Invoke(null, new object[] { clips[UnityEngine.Random.Range(0, clips.Length)], 0, false });
        }

        public static void Stop() => s_stop?.Invoke(null, null);
    }
}
