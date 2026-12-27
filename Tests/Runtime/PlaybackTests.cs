using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;
using Object = UnityEngine.Object;

namespace Yasin.AudioSystem2.Tests
{
    internal sealed class PlaybackTests
    {
        private readonly List<Object> _created = new List<Object>();
        private AudioListener _listener;

        private static IReadOnlyList<Voice> Voices => SoundPlayer.ActiveVoices;
        private static SoundResult LastResult => SoundLog.Entries.Last().Result;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _listener = Keep(new GameObject("Listener")).AddComponent<AudioListener>();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            AudioListener.pause = false;
            AudioVolume.Master = AudioVolume.Effects = AudioVolume.Music = 1f;
            foreach (Voice voice in Voices)
                voice.Stop(0f);
            Music.Stop(0f);
            yield return null;
            yield return null;
            Assert.That(Voices, Is.Empty);
            _created.ForEach(Object.DestroyImmediate);
            _created.Clear();
        }

        private T Keep<T>(T item) where T : Object
        {
            _created.Add(item);
            return item;
        }

        private Sound Create(float seconds = 2f, int clipCount = 1, bool loop = false)
        {
            var sound = Keep(ScriptableObject.CreateInstance<Sound>());
            sound.settings.cooldown = 0f;
            sound.loop = loop;
            for (int i = 0; i < clipCount; i++)
                sound.clips.Add(Keep(AudioClip.Create($"Clip{i}", (int)(44100 * seconds), 1, 44100, false)));
            return sound;
        }

        private static IEnumerator Wait(float seconds)
        {
            yield return new WaitForSecondsRealtime(seconds);
            yield return null;
        }

        [UnityTest]
        public IEnumerator VoiceIsReusedAfterTheSoundEnds()
        {
            Playback first = Create(0.1f).Play();
            Assert.That(first.IsPlaying);
            yield return Wait(0.5f);
            Assert.That(first.IsPlaying, Is.False);
            Assert.That(Voices, Is.Empty);

            int sources = Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Length;
            Create().Play();
            first.SetVolume(0f).Stop();
            yield return null;
            Assert.That(Voices.Single().CurrentVolume, Is.EqualTo(1f), "An old handle must not affect the next sound.");
            Assert.That(Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None), Has.Length.EqualTo(sources));
        }

        [Test]
        public void PositionDecidesBetween2DAnd3D()
        {
            Create().Play();
            Create().Play(new Vector3(1f, 2f, 3f));
            Assert.That(Voices.Select(voice => voice.IsSpatial), Is.EqualTo(new[] { false, true }));
            Assert.That(Voices[1].Position, Is.EqualTo(new Vector3(1f, 2f, 3f)));
        }

        /// <summary>Measures the mixed output. The signal is far too quiet to be noticed on speakers.</summary>
        [UnityTest]
        public IEnumerator Distance_FadesToSilenceAtTheRange()
        {
            Sound sound = Create(loop: true);
            sound.settings.range = 10f;
            var samples = new float[44100 * 2];
            for (int i = 0; i < samples.Length; i++)
                samples[i] = 0.001f * Mathf.Sin(i * 0.1f);
            sound.clips[0].SetData(samples, 0);

            var levels = new List<float>();
            // The first call only starts the capture and returns silence.
            AudioListener.GetOutputData(new float[1024], 0);
            foreach (float distance in new[] { 0.01f, 5f, 10f })
            {
                Playback playback = sound.Play(Vector3.forward * distance);
                yield return Wait(0.4f);
                var output = new float[1024];
                AudioListener.GetOutputData(output, 0);
                levels.Add(Mathf.Sqrt(output.Sum(value => value * value) / output.Length));
                playback.Stop();
                yield return Wait(0.1f);
            }

            Assume.That(levels[0], Is.GreaterThan(0f), "This machine has no audio output.");
            Assert.That(levels[1] / levels[0], Is.EqualTo(0.25f).Within(0.05f));
            Assert.That(levels[2] / levels[0], Is.LessThan(0.01f));
        }

        [UnityTest]
        public IEnumerator Limit_ReplacesTheOldest()
        {
            Sound sound = Create();
            sound.settings.limit = 2;
            Playback[] playbacks = { sound.Play(), sound.Play(), sound.Play() };

            Assert.That(playbacks.Select(playback => playback.IsPlaying), Is.EqualTo(new[] { false, true, true }));
            yield return Wait(0.2f);
            Assert.That(Voices, Has.Count.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator Cooldown_SkipsRepeats()
        {
            Sound sound = Create();
            sound.settings.cooldown = 0.2f;
            Assert.That(sound.Play().IsPlaying);
            Assert.That(sound.Play().IsPlaying, Is.False);
            Assert.That(LastResult, Is.EqualTo(SoundResult.Cooldown));
            yield return Wait(0.3f);
            Assert.That(sound.Play().IsPlaying);
        }

        [Test]
        public void Loops_IgnoreCooldownAndLimit()
        {
            Sound sound = Create(loop: true);
            sound.settings.cooldown = 10f;
            sound.settings.limit = 1;
            Assert.That(sound.Play().IsPlaying && sound.Play().IsPlaying);
        }

        [Test]
        public void OutOfRange_DoesNotTakeAVoice()
        {
            Sound sound = Create();
            sound.settings.range = 10f;
            Assert.That(sound.Play(Vector3.right * 11f).IsPlaying, Is.False);
            Assert.That(LastResult, Is.EqualTo(SoundResult.OutOfRange));
            Assert.That(sound.Play(Vector3.right * 9f).IsPlaying);

            sound.loop = true;
            Assert.That(sound.Play(Vector3.right * 11f).IsPlaying, "The listener can still come closer to a loop.");
        }

        [UnityTest]
        public IEnumerator Follow_MovesAndLoopsEndWithTheObject([Values] bool destroy)
        {
            Transform target = Keep(new GameObject("Target")).transform;
            Playback loop = Create(loop: true).Play(target);
            Playback once = Create(5f).Play(target);

            target.position = Vector3.up * 4f;
            yield return null;
            yield return null;
            Assert.That(Voices.All(voice => voice.Position == Vector3.up * 4f));

            if (destroy)
                Object.Destroy(target.gameObject);
            else
                target.gameObject.SetActive(false);
            yield return Wait(0.5f);
            Assert.That(loop.IsPlaying, Is.False);
            Assert.That(once.IsPlaying);
            Assert.That(Voices, Has.Count.EqualTo(1));
        }

        [Test]
        public void Clips_NeverRepeatInARow()
        {
            Sound sound = Create(clipCount: 3);
            sound.settings.limit = 0;
            for (int i = 0; i < 60; i++)
                sound.Play();

            AudioClip[] order = Voices.Select(voice => voice.Clip).ToArray();
            Assert.That(order.Zip(order.Skip(1), (a, b) => a != b), Is.All.True);
            Assert.That(order.Distinct().Count(), Is.EqualTo(3));
        }

        [Test]
        public void MissingClips_AreReportedOnce()
        {
            Sound sound = Create(clipCount: 0);
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("has no clip"));
            Assert.That(sound.Play().IsPlaying, Is.False);
            sound.clips.Add(null);
            sound.clips.Add(Keep(AudioClip.Create("Only", 44100, 1, 44100, false)));
            Assert.That(sound.Play().IsPlaying && sound.Play().IsPlaying, "One usable clip may repeat.");
        }

        [Test]
        public void UnassignedField_GivesAClearError()
        {
            Sound missing = Create();
            Object.DestroyImmediate(missing);
            Assert.Throws<MissingReferenceException>(() => missing.Play());
        }

        [UnityTest]
        public IEnumerator Group_SharesSettingsAndSoundsCanReplaceThem()
        {
            var group = Keep(ScriptableObject.CreateInstance<SoundGroup>());
            group.volume = 0.5f;
            group.settings.range = 7f;
            Sound sound = Create();
            sound.group = group;
            sound.settings.range = 99f;
            Assert.That(sound.Range, Is.EqualTo(7f));
            sound.overrides = SoundOverrides.Range;
            Assert.That(sound.Range, Is.EqualTo(99f));

            sound.volume = 0.5f;
            sound.Play().SetVolume(0.5f);
            Assert.That(Voices[0].CurrentVolume, Is.EqualTo(0.125f).Within(0.001f));

            group.volume = 1f;
            yield return null;
            Assert.That(Voices[0].CurrentVolume, Is.EqualTo(0.25f).Within(0.001f), "Changes are heard while it plays.");
        }

        [UnityTest]
        public IEnumerator Volumes_AreSeparate()
        {
            Create().Play();
            Music.Play(Create(), 0f);
            AudioVolume.Effects = 0.5f;
            AudioVolume.Master = 0.5f;
            yield return null;
            Assert.That(Voices[0].CurrentVolume, Is.EqualTo(0.25f).Within(0.001f));
            Assert.That(Voices[1].CurrentVolume, Is.EqualTo(1f));
            Assert.That(AudioVolume.Master, Is.EqualTo(0.5f).Within(0.001f));

            AudioVolume.Effects = 0f;
            Create().Play();
            Assert.That(LastResult, Is.EqualTo(SoundResult.Muted));
        }

        [UnityTest]
        public IEnumerator ListenerPause_KeepsEffectsAndLetsMusicContinue()
        {
            Playback effect = Create(0.3f).Play();
            Music.Play(Create(0.3f, clipCount: 2), 0f);
            var menu = Keep(ScriptableObject.CreateInstance<SoundGroup>());
            menu.playWhilePaused = true;
            Sound click = Create(0.1f);
            click.group = menu;
            click.overrides = (SoundOverrides)~0;

            AudioListener.pause = true;
            AudioClip firstPiece = Voices[1].Clip;
            Playback menuClick = click.Play();
            yield return Wait(0.6f);
            Assert.That(effect.IsPlaying);
            Assert.That(menuClick.IsPlaying, Is.False);
            Assert.That(Voices[1].Clip, Is.Not.SameAs(firstPiece));

            AudioListener.pause = false;
            yield return Wait(0.6f);
            Assert.That(effect.IsPlaying, Is.False);
        }

        [UnityTest]
        public IEnumerator Music_CrossfadesAndContinuesTheSamePiece()
        {
            Sound calm = Create();
            Sound battle = Create();
            Music.Play(calm, 0f);
            Music.Play(calm, 0f);
            Assert.That(Voices, Has.Count.EqualTo(1));

            Music.Play(battle, 0.5f);
            Assert.That(Music.Current, Is.SameAs(battle));
            yield return Wait(0.2f);
            Assert.That(Voices, Has.Count.EqualTo(2));
            Assert.That(Voices.Sum(voice => voice.CurrentVolume * voice.CurrentVolume), Is.EqualTo(1f).Within(0.05f));

            Music.Play(calm, 0.5f);
            Assert.That(Voices, Has.Count.EqualTo(2), "Returning continues the piece that is fading out.");
            yield return Wait(0.8f);
            Assert.That(Voices.Single().Sound, Is.SameAs(calm));

            Music.Stop(0.2f);
            Assert.That(Music.Current, Is.Null);
            yield return Wait(0.4f);
            Assert.That(Voices, Is.Empty);
        }

        [UnityTest]
        public IEnumerator Stop_FadesOut()
        {
            Playback playback = Create(loop: true).Play();
            playback.Stop(0.4f);
            Assert.That(playback.IsPlaying, Is.False);
            yield return Wait(0.15f);
            Assert.That(Voices.Single().CurrentVolume, Is.InRange(0.05f, 0.98f));
            yield return Wait(0.5f);
            Assert.That(Voices, Is.Empty);
        }

        [UnityTest]
        public IEnumerator StopAll_StopsEverythingExceptMusic([Values(0f, 0.2f)] float fade)
        {
            Sound music = Create();
            Music.Play(music, 0f);
            Playback loop = Create(loop: true).Play();
            Playback positioned = Create().Play(Vector3.forward);

            Sound.StopAll(fade);
            Assert.That(loop.IsPlaying || positioned.IsPlaying, Is.False);
            yield return Wait(0.5f);
            Assert.That(Voices.Single().Sound, Is.SameAs(music));
            Assert.That(Music.Current, Is.SameAs(music));

            Assert.That(Create().Play().IsPlaying, "New sounds can start afterwards");
        }

        [UnityTest]
        public IEnumerator StopAll_WhilePaused_LeavesNothingToContinue()
        {
            Create(loop: true).Play();
            AudioListener.pause = true;
            yield return null;
            Sound.StopAll(1f);
            AudioListener.pause = false;
            yield return Wait(0.2f);
            Assert.That(Voices, Is.Empty);
        }

        [UnityTest]
        public IEnumerator UnloadedSound_EndsQuietly()
        {
            Sound sound = Create(loop: true);
            sound.Play();
            Object.DestroyImmediate(sound);
            yield return null;
            yield return null;
            Assert.That(Voices, Is.Empty);
        }

        [UnityTest]
        public IEnumerator Play_DoesNotAllocateOnceWarm()
        {
            Sound sound = Create(clipCount: 2);
            sound.settings.limit = 0;
            for (int i = 0; i < 20; i++)
                sound.Play(Vector3.one);
            foreach (Voice voice in Voices)
                voice.Stop(0f);
            yield return null;
            yield return null;
            Assert.That(() =>
            {
                for (int i = 0; i < 10; i++)
                    sound.Play(Vector3.one).SetPitch(1.1f);
            }, Is.Not.AllocatingGCMemory());
        }
    }
}
