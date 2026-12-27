namespace Yasin.AudioSystem2
{
    /// <summary>
    /// One playing sound. Can be ignored for short sounds. After the sound has ended, or if it never started,
    /// every call does nothing.
    /// </summary>
    public readonly struct Playback
    {
        private readonly Voice _voice;
        private readonly int _id;

        internal Playback(Voice voice)
        {
            _voice = voice;
            _id = voice.Id;
        }

        /// <summary>False once the sound has ended or started to fade out.</summary>
        public bool IsPlaying => IsCurrent && !_voice.IsStopping;

        private bool IsCurrent => _voice != null && _voice.Id == _id;

        public void Stop(float fade = 0f)
        {
            if (IsCurrent)
                _voice.Stop(fade);
        }

        /// <summary>Multiplies the volume from the asset, for example by the strength of an impact.</summary>
        public Playback SetVolume(float multiplier)
        {
            if (IsCurrent)
                _voice.SetVolume(multiplier);
            return this;
        }

        /// <summary>Multiplies the pitch from the asset, for example for an engine or a combo.</summary>
        public Playback SetPitch(float multiplier)
        {
            if (IsCurrent)
                _voice.SetPitch(multiplier);
            return this;
        }
    }
}
