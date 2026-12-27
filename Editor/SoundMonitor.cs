using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Yasin.AudioSystem2.Editor
{
    /// <summary>Describes what the sound player does, in words that say what to change.</summary>
    internal static class SoundMonitor
    {
        internal readonly struct Row
        {
            public readonly string Name;
            public readonly string Result;
            public readonly bool IsProblem;
            public readonly string Place;
            public readonly string Time;
            /// <summary>Object to select: the one that was followed, or the sound.</summary>
            public readonly Object Target;

            public Row(string name, string result, bool isProblem, string place, string time, Object target)
            {
                Name = name;
                Result = result;
                IsProblem = isProblem;
                Place = place;
                Time = time;
                Target = target;
            }
        }

        /// <summary>One line about everything that can silence the whole game.</summary>
        public static string DescribeState()
        {
            if (!Application.isPlaying)
                return "Enter play mode to see which sounds play, and why others do not.";
            if (UnityEditor.EditorUtility.audioMasterMute)
                return "The Game view is muted. Turn off Mute Audio in its toolbar.";

            string volumes = $"Volume: master {Percent(AudioVolume.Master)}, effects {Percent(AudioVolume.Effects)}, music {Percent(AudioVolume.Music)}.";
            return AudioListener.pause ? $"{volumes} Paused by AudioListener.pause." : volumes;
        }

        public static IEnumerable<Row> Playing() => SoundPlayer.ActiveVoices
            .Where(voice => voice.Sound != null)
            .Select(voice =>
            {
                float volume = voice.CurrentVolume * AudioListener.volume * Attenuation(voice);
                string heard = Percent(volume);
                if (voice.IsMusic)
                    heard += ", music";
                else if (voice.Loops)
                    heard += ", loop";
                if (voice.IsStopping)
                    heard += ", fading out";
                bool isSilent = volume < 0.005f && !voice.IsStopping;
                return new Row(SoundAssets.DisplayName(voice.Sound), heard, isSilent,
                    DescribePlace(voice.IsSpatial ? voice.Position : (Vector3?)null, voice.Target, DistanceTo(voice)),
                    string.Empty, voice.Target != null ? voice.Target.gameObject : (Object)voice.Sound);
            });

        /// <summary>Newest first. Repetitions of the same result are combined.</summary>
        public static List<Row> Recent()
        {
            var rows = new List<Row>();
            SoundLogEntry[] entries = SoundLog.Entries.Reverse().Where(entry => entry.Sound != null).ToArray();
            for (int i = 0; i < entries.Length;)
            {
                SoundLogEntry entry = entries[i];
                int count = 1;
                while (i + count < entries.Length && entries[i + count].Sound == entry.Sound && entries[i + count].Result == entry.Result)
                    count++;
                i += count;

                string name = SoundAssets.DisplayName(entry.Sound);
                rows.Add(new Row(count > 1 ? $"{name}  \u00d7{count}" : name, Describe(entry), entry.Result != SoundResult.Played,
                    DescribePlace(entry.Position, entry.Target, entry.Distance), FormattableString.Invariant($"{entry.Time:0.0} s"),
                    entry.Target != null ? entry.Target.gameObject : (Object)entry.Sound));
            }
            return rows;
        }

        internal static string Describe(SoundLogEntry entry)
        {
            Sound sound = entry.Sound;
            switch (entry.Result)
            {
                case SoundResult.Played:
                    return "Played";
                case SoundResult.Muted:
                    return "Silent: a volume is 0";
                case SoundResult.NoListener:
                    return "Silent: no Audio Listener in the scene";
                case SoundResult.Paused:
                    return "Waiting: audio is paused";
                case SoundResult.Cooldown:
                    return FormattableString.Invariant($"Skipped: repeated within {sound.Cooldown:0.###} s (cooldown)");
                case SoundResult.OutOfRange:
                    return FormattableString.Invariant($"Skipped: {entry.Distance:0.#} m away, range is {sound.Range:0.#} m");
                case SoundResult.NoClip:
                    return "Skipped: no clip assigned";
                case SoundResult.Replaced:
                    return $"Cut off: more than {sound.Limit} at once (limit)";
                default:
                    throw new ArgumentOutOfRangeException(nameof(entry));
            }
        }

        private static float DistanceTo(Voice voice)
        {
            AudioListener listener = voice.IsSpatial ? SoundPlayer.Listener : null;
            return listener != null ? Vector3.Distance(listener.transform.position, voice.Position) : 0f;
        }

        private static float Attenuation(Voice voice)
        {
            if (SoundPlayer.Listener == null)
                return 0f;
            float remaining = Mathf.Clamp01(1f - DistanceTo(voice) / voice.Sound.Range);
            return remaining * remaining;
        }

        private static string DescribePlace(Vector3? position, Transform target, float distance)
        {
            if (!position.HasValue)
                return "Everywhere (2D)";
            string place = target != null ? target.name : position.Value.ToString("0.#", CultureInfo.InvariantCulture);
            return FormattableString.Invariant($"{place}, {distance:0.#} m away");
        }

        private static string Percent(float value) => $"{Mathf.RoundToInt(value * 100f)}%";
    }
}
