using System;
using System.Collections.Generic;
using UnityEngine;

namespace Yasin.AudioSystem2
{
    internal enum SoundResult
    {
        Played,
        /// <summary>Started, but volumes make it silent.</summary>
        Muted,
        NoListener,
        /// <summary>Waits for <see cref="AudioListener.pause"/> to end.</summary>
        Paused,
        Cooldown,
        OutOfRange,
        NoClip,
        /// <summary>Played, but was cut off because the limit was reached.</summary>
        Replaced
    }

    internal readonly struct SoundLogEntry
    {
        public readonly float Time;
        public readonly Sound Sound;
        public readonly SoundResult Result;
        public readonly Vector3? Position;
        public readonly Transform Target;
        /// <summary>Meters to the listener, or 0 for a sound without a position.</summary>
        public readonly float Distance;

        public SoundLogEntry(Sound sound, SoundResult result, Vector3? position, Transform target)
        {
            Time = UnityEngine.Time.realtimeSinceStartup;
            Sound = sound;
            Result = result;
            Position = position;
            Target = target;
            AudioListener listener = position.HasValue ? SoundPlayer.Listener : null;
            Distance = listener != null ? Vector3.Distance(listener.transform.position, position.Value) : 0f;
        }
    }

    /// <summary>Remembers what happened to recent sounds. Exists only in the Editor.</summary>
    internal static class SoundLog
    {
        public const int Capacity = 200;

        private static readonly Queue<SoundLogEntry> s_entries = new Queue<SoundLogEntry>(Capacity);

        /// <summary>Oldest first.</summary>
        public static IReadOnlyCollection<SoundLogEntry> Entries => s_entries;

        /// <summary>Changes with every entry.</summary>
        public static int Version { get; private set; }

        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        public static void Add(Sound sound, SoundResult result, Vector3? position, Transform target)
        {
            if (s_entries.Count == Capacity)
                s_entries.Dequeue();
            s_entries.Enqueue(new SoundLogEntry(sound, result, position, target));
            Version++;
        }

        public static void Clear()
        {
            s_entries.Clear();
            Version++;
        }
    }
}
