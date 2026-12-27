using System;
using UnityEngine;

namespace Yasin.AudioSystem2
{
    /// <summary>Settings a group shares with its sounds. A sound can replace each of them.</summary>
    [Serializable]
    internal struct SoundSettings
    {
        [Min(0.1f), Tooltip("Distance in meters at which a sound played at a position becomes silent.")]
        public float range;

        [Min(0f), Tooltip("Seconds before the same sound can start again. Looping sounds ignore it.")]
        public float cooldown;

        [Min(0), Tooltip("How many of the same sound can play at once. One more replaces the oldest. 0 is unlimited. Looping sounds ignore it.")]
        public int limit;

        public static SoundSettings Default => new SoundSettings { range = 30f, cooldown = 0.05f, limit = 4 };
    }

    [Flags]
    internal enum SoundOverrides
    {
        None = 0,
        Range = 1,
        Cooldown = 2,
        Limit = 4
    }
}
