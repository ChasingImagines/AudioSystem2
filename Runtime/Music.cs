namespace Yasin.AudioSystem2
{
    /// <summary>
    /// Background music. One piece plays at a time and continues across scenes. A sound with several clips plays them
    /// one after another in random order, a single clip repeats.
    /// </summary>
    public static class Music
    {
        /// <summary>The piece that is playing, or null.</summary>
        public static Sound Current => SoundPlayer.CurrentMusic;

        /// <summary>Changes to another piece. If it is already playing, it continues without a restart.</summary>
        /// <param name="fade">Seconds in which the old piece fades out while the new one fades in.</param>
        public static void Play(Sound sound, float fade = 1f) => SoundPlayer.PlayMusic(sound, fade);

        public static void Stop(float fade = 1f) => SoundPlayer.StopMusic(fade);
    }
}
