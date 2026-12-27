using System.Collections.Generic;
using UnityEngine;

namespace Yasin.AudioSystem2
{
    /// <summary>What is remembered about a sound while the game runs.</summary>
    internal sealed class SoundHistory
    {
        public float LastStart = float.NegativeInfinity;
        public AudioClip LastClip;

        /// <summary>Voices that count towards the limit, oldest first.</summary>
        public readonly List<Voice> Voices = new List<Voice>();
    }
}
