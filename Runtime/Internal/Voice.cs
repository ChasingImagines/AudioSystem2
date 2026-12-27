using UnityEngine;

namespace Yasin.AudioSystem2
{
    /// <summary>A reusable AudioSource. Applies fades, volumes and movement while a sound plays.</summary>
    internal sealed class Voice
    {
        // Reaches silence at the range of the sound, unlike Unity's logarithmic default, which never does.
        private static readonly AnimationCurve s_rolloff = CreateRolloff();

        private readonly AudioSource _source;
        private readonly Transform _transform;

        private SoundHistory _history;
        private Transform _target;
        private bool _hasTarget;
        private float _basePitch;
        private float _pitch;
        private float _volume;
        private float _fade;
        private float _fadeSpeed;

        /// <summary>Changes whenever the voice starts or ends, so that an old <see cref="Playback"/> cannot affect a new sound.</summary>
        public int Id { get; private set; }

        public Sound Sound { get; private set; }
        public AudioClip Clip => _source.clip;
        public bool IsMusic { get; private set; }
        public bool IsSpatial { get; private set; }
        public bool IsStopping { get; private set; }
        public bool Loops => _source.loop;
        public Transform Target => _hasTarget ? _target : null;
        public Vector3 Position => _transform.position;
        /// <summary>Volume of the source, before distance and master volume.</summary>
        public float CurrentVolume => _source.volume;

        public Voice(Transform parent)
        {
            var gameObject = new GameObject("Voice");
            _transform = gameObject.transform;
            _transform.SetParent(parent);
            _source = gameObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            // Voices jump between positions, which would be heard as a change in pitch.
            _source.dopplerLevel = 0f;
            _source.rolloffMode = AudioRolloffMode.Custom;
            _source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, s_rolloff);
        }

        public void Start(Sound sound, AudioClip clip, Vector3? position, Transform target, bool isMusic, float fade)
        {
            Id++;
            Sound = sound;
            IsMusic = isMusic;
            IsSpatial = position.HasValue;
            IsStopping = false;
            _target = target;
            _hasTarget = target != null;
            _volume = 1f;
            _pitch = 1f;
            _basePitch = isMusic ? 1f : Random.Range(sound.pitch.x, sound.pitch.y);
            _fade = fade > 0f ? 0f : 1f;
            _fadeSpeed = fade > 0f ? 1f / fade : 0f;

            if (position.HasValue)
                _transform.position = position.Value;
            _source.clip = clip;
            _source.loop = isMusic ? sound.clips.Count == 1 : sound.loop;
            // Priority 0 keeps music audible when more sounds play than the hardware can mix.
            _source.priority = isMusic ? 0 : 128;
            _source.spatialBlend = position.HasValue ? 1f : 0f;
            Apply();
            _source.Play();
        }

        /// <summary>Counts this voice towards the limit of its sound until it ends.</summary>
        public void CountIn(SoundHistory history)
        {
            _history = history;
            history.Voices.Add(this);
        }

        /// <summary>Continues with another clip at the same volume.</summary>
        public void Continue(AudioClip clip)
        {
            _source.clip = clip;
            _source.Play();
        }

        public void SetVolume(float multiplier)
        {
            _volume = Mathf.Max(0f, multiplier);
            Apply();
        }

        public void SetPitch(float multiplier)
        {
            _pitch = Mathf.Max(0f, multiplier);
            Apply();
        }

        public void Stop(float fade)
        {
            IsStopping = true;
            // A paused source would never finish fading.
            if (fade <= 0f || IsPaused)
                _source.Stop();
            _fadeSpeed = fade > 0f ? -1f / fade : -float.MaxValue;
        }

        /// <summary>Fades back in after <see cref="Stop"/>, starting at the current volume.</summary>
        public void Resume(float fade)
        {
            IsStopping = false;
            _fadeSpeed = fade > 0f ? 1f / fade : float.MaxValue;
        }

        /// <summary>Returns false once the sound has ended.</summary>
        public bool Update(float deltaTime)
        {
            if (Sound == null)
                return false;
            if (IsPaused)
                return true;

            if (_hasTarget)
                Follow();

            if (_fadeSpeed != 0f)
            {
                _fade = Mathf.Clamp01(_fade + _fadeSpeed * deltaTime);
                if (_fade <= 0f && IsStopping)
                    return false;
                if (_fade >= 1f)
                    _fadeSpeed = 0f;
            }

            // Every frame, so that volumes and settings can be adjusted while the game runs.
            Apply();
            return _source.isPlaying;
        }

        public void End()
        {
            Id++;
            _source.Stop();
            _source.clip = null;
            _source.outputAudioMixerGroup = null;
            _history?.Voices.Remove(this);
            _history = null;
            Sound = null;
            _target = null;
            _hasTarget = false;
        }

        private bool IsPaused => AudioListener.pause && !_source.ignoreListenerPause;

        private void Follow()
        {
            if (_target != null && _target.gameObject.activeInHierarchy)
            {
                _transform.position = _target.position;
                return;
            }

            _hasTarget = false;
            if (_source.loop && !IsStopping)
                Stop(0.2f);
        }

        private void Apply()
        {
            float slider = IsMusic ? AudioVolume.Music : AudioVolume.Effects;
            // The sine keeps the loudness constant while two pieces of music cross.
            float fade = Mathf.Sin(_fade * Mathf.PI * 0.5f);
            _source.volume = Sound.Volume * _volume * fade * AudioVolume.ToGain(slider);
            _source.pitch = _basePitch * _pitch;
            _source.maxDistance = Sound.Range;

            SoundGroup group = Sound.group;
            _source.ignoreListenerPause = IsMusic || (group != null && group.playWhilePaused);
            _source.outputAudioMixerGroup = group != null ? group.mixerGroup : null;
        }

        private static AnimationCurve CreateRolloff()
        {
            const int steps = 16;
            var keys = new Keyframe[steps + 1];
            for (int i = 0; i <= steps; i++)
            {
                float distance = (float)i / steps;
                float remaining = 1f - distance;
                keys[i] = new Keyframe(distance, remaining * remaining, -2f * remaining, -2f * remaining);
            }
            return new AnimationCurve(keys);
        }
    }
}
