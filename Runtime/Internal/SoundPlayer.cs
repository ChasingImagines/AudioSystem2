using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Yasin.AudioSystem2
{
    /// <summary>Creates itself on first use, survives scene changes and owns every voice.</summary>
    [AddComponentMenu("")]
    internal sealed class SoundPlayer : MonoBehaviour
    {
        private const float ReplaceFade = 0.05f;

        private static SoundPlayer s_instance;
        private static bool s_isQuitting;

        private readonly List<Voice> _active = new List<Voice>();
        private readonly Stack<Voice> _free = new Stack<Voice>();
        private readonly Dictionary<Sound, SoundHistory> _history = new Dictionary<Sound, SoundHistory>();
        private AudioListener _listener;
        private Voice _music;

        public static IReadOnlyList<Voice> ActiveVoices => s_instance != null ? s_instance._active : (IReadOnlyList<Voice>)Array.Empty<Voice>();

        public static Sound CurrentMusic => s_instance != null && s_instance._music != null ? s_instance._music.Sound : null;

        /// <summary>The enabled listener, or null.</summary>
        public static AudioListener Listener
        {
            get
            {
                if (s_instance == null)
                    return null;
                if (s_instance._listener == null || !s_instance._listener.isActiveAndEnabled)
                    s_instance._listener = FindAnyObjectByType<AudioListener>();
                return s_instance._listener;
            }
        }

        public static Playback Play(Sound sound, Vector3? position, Transform target)
        {
            // In the Editor an empty field holds a placeholder on which methods can be called.
            if (sound == null)
                throw new MissingReferenceException("Cannot play a sound that is not assigned or was deleted.");

            SoundPlayer player = GetInstance();
            return player != null ? player.StartSound(sound, position, target) : default;
        }

        public static void StopSounds(float fade)
        {
            foreach (Voice voice in ActiveVoices)
            {
                if (!voice.IsMusic)
                    voice.Stop(fade);
            }
        }

        public static void PlayMusic(Sound sound, float fade)
        {
            if (sound == null)
                throw new ArgumentNullException(nameof(sound));

            SoundPlayer player = GetInstance();
            if (player != null)
                player.StartMusic(sound, fade);
        }

        public static void StopMusic(float fade)
        {
            if (s_instance == null || s_instance._music == null)
                return;
            s_instance._music.Stop(fade);
            s_instance._music = null;
        }

        private static SoundPlayer GetInstance()
        {
            if (s_instance == null && Application.isPlaying && !s_isQuitting)
            {
                var gameObject = new GameObject("AudioSystem 2");
                DontDestroyOnLoad(gameObject);
                s_instance = gameObject.AddComponent<SoundPlayer>();
            }
            return s_instance;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            s_instance = null;
            s_isQuitting = false;
            SoundLog.Clear();
            Application.quitting -= OnQuitting;
            Application.quitting += OnQuitting;
        }

        private static void OnQuitting() => s_isQuitting = true;

        private Playback StartSound(Sound sound, Vector3? position, Transform target)
        {
            SoundHistory history = HistoryOf(sound);
            AudioClip clip = PickClip(sound, history.LastClip);
            if (clip == null)
            {
                Debug.LogWarning($"[AudioSystem] '{sound.name}' has no clip.", sound);
                SoundLog.Add(sound, SoundResult.NoClip, position, target);
                return default;
            }

            // Loops are started and stopped on purpose, so every request counts.
            if (!sound.loop)
            {
                if (Time.unscaledTime - history.LastStart < sound.Cooldown)
                {
                    SoundLog.Add(sound, SoundResult.Cooldown, position, target);
                    return default;
                }

                // Would be silent, but could replace one that is heard.
                if (position.HasValue && IsOutOfRange(position.Value, sound.Range))
                {
                    SoundLog.Add(sound, SoundResult.OutOfRange, position, target);
                    return default;
                }

                history.LastStart = Time.unscaledTime;
                MakeRoom(sound, history);
            }

            history.LastClip = clip;
            Voice voice = TakeVoice();
            voice.Start(sound, clip, position, target, false, 0f);
            if (!sound.loop)
                voice.CountIn(history);
            SoundLog.Add(sound, Describe(voice), position, target);
            return new Playback(voice);
        }

        private void StartMusic(Sound sound, float fade)
        {
            if (_music != null && _music.Sound == sound)
                return;

            StopMusic(fade);

            // Changing back while the piece still fades out continues it instead of starting a second copy.
            Voice previous = _active.Find(voice => voice.IsMusic && voice.Sound == sound);
            if (previous != null)
            {
                previous.Resume(fade);
                _music = previous;
                return;
            }

            SoundHistory history = HistoryOf(sound);
            AudioClip clip = PickClip(sound, history.LastClip);
            if (clip == null)
            {
                Debug.LogWarning($"[AudioSystem] '{sound.name}' has no clip.", sound);
                SoundLog.Add(sound, SoundResult.NoClip, null, null);
                return;
            }

            history.LastClip = clip;
            _music = TakeVoice();
            _music.Start(sound, clip, null, null, true, fade);
            SoundLog.Add(sound, Describe(_music), null, null);
        }

        // After Update, when followed objects have moved.
        private void LateUpdate()
        {
            // A long frame, such as a scene change, must not skip a fade.
            float deltaTime = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                Voice voice = _active[i];
                if (voice.Update(deltaTime))
                    continue;

                if (voice == _music && ContinueMusic())
                    continue;

                Release(voice, i);
            }
        }

        private bool ContinueMusic()
        {
            Sound sound = _music.Sound;
            if (sound == null)
                return false;

            SoundHistory history = HistoryOf(sound);
            AudioClip next = PickClip(sound, history.LastClip);
            if (next == null)
                return false;

            history.LastClip = next;
            _music.Continue(next);
            return true;
        }

        private void Release(Voice voice, int index)
        {
            if (voice == _music)
                _music = null;
            voice.End();
            _active.RemoveAt(index);
            _free.Push(voice);
        }

        private Voice TakeVoice()
        {
            Voice voice = _free.Count > 0 ? _free.Pop() : new Voice(transform);
            _active.Add(voice);
            return voice;
        }

        private static void MakeRoom(Sound sound, SoundHistory history)
        {
            int limit = sound.Limit;
            while (limit > 0 && history.Voices.Count >= limit)
            {
                Voice oldest = history.Voices[0];
                history.Voices.RemoveAt(0);
                if (oldest.IsStopping)
                    continue;
                SoundLog.Add(sound, SoundResult.Replaced, oldest.IsSpatial ? oldest.Position : (Vector3?)null, oldest.Target);
                oldest.Stop(ReplaceFade);
            }
        }

        private static bool IsOutOfRange(Vector3 position, float range)
        {
            AudioListener listener = Listener;
            return listener != null && (listener.transform.position - position).sqrMagnitude > range * range;
        }

        private static SoundResult Describe(Voice voice)
        {
            if (Listener == null)
                return SoundResult.NoListener;
            SoundGroup group = voice.Sound.group;
            if (AudioListener.pause && !voice.IsMusic && (group == null || !group.playWhilePaused))
                return SoundResult.Paused;

            float slider = voice.IsMusic ? AudioVolume.Music : AudioVolume.Effects;
            return voice.Sound.Volume * slider * AudioListener.volume <= 0f ? SoundResult.Muted : SoundResult.Played;
        }

        private SoundHistory HistoryOf(Sound sound)
        {
            if (!_history.TryGetValue(sound, out SoundHistory history))
                _history[sound] = history = new SoundHistory();
            return history;
        }

        /// <summary>Picks among the assigned clips, leaving out the last one if there is a choice.</summary>
        private static AudioClip PickClip(Sound sound, AudioClip last)
        {
            List<AudioClip> clips = sound.clips;
            if (clips.Count == 1)
                return clips[0];

            int candidates = 0;
            AudioClip picked = null;
            foreach (AudioClip clip in clips)
            {
                // Each candidate replaces the pick with a chance of 1 in n, which makes all equally likely.
                if (clip != null && clip != last && Random.Range(0, ++candidates) == 0)
                    picked = clip;
            }
            return picked != null ? picked : clips.Contains(last) ? last : null;
        }
    }
}
