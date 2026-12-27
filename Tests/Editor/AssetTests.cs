using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Yasin.AudioSystem2.Editor;
using Object = UnityEngine.Object;

namespace Yasin.AudioSystem2.Tests
{
    internal sealed class AssetTests
    {
        private string _group;
        private string _folder;

        [SetUp]
        public void SetUp()
        {
            _group = "Test" + Guid.NewGuid().ToString("N");
            _folder = $"Assets/{_group}";
            AssetDatabase.CreateFolder("Assets", _group);
        }

        [TearDown]
        public void TearDown() => AssetDatabase.DeleteAsset(_folder);

        /// <summary>Writes a silent WAV file.</summary>
        private AudioClip CreateClip(string name, float seconds = 0.1f)
        {
            int size = (int)(8000 * seconds) * 2;
            string path = $"{_folder}/{name}.wav";
            using (var writer = new BinaryWriter(File.Create(path)))
            {
                writer.Write("RIFF".ToCharArray());
                writer.Write(36 + size);
                writer.Write("WAVEfmt ".ToCharArray());
                writer.Write(16);
                writer.Write((short)1);
                writer.Write((short)1);
                writer.Write(8000);
                writer.Write(16000);
                writer.Write((short)2);
                writer.Write((short)16);
                writer.Write("data".ToCharArray());
                writer.Write(size);
                writer.Write(new byte[size]);
            }
            AssetDatabase.ImportAsset(path);
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }

        private List<SoundTable.Change> Import(string csv, bool dryRun = false) =>
            SoundTable.Import(csv.Replace("G/", _group + "/").Replace("@", _folder), dryRun, _folder);

        private Sound Get(string name) => SoundAssets.SoundsOf(SoundAutomation.FindGroup(_group)).Single(sound => sound.name == name);

        [Test]
        public void Clips_BecomeSoundsWithVariations()
        {
            SoundGroup group = SoundAutomation.CreateGroup(_group, _folder);
            AudioClip[] clips = { CreateClip("step_02"), CreateClip("step_01"), CreateClip("Hit"), CreateClip("Track 1", 11f), CreateClip("Track 2", 11f), CreateClip("Door (1)") };
            SoundAssets.AddFromClips(group, clips);

            Assert.That(SoundAssets.SoundsOf(group).Select(sound => (sound.name, sound.clips.Count)), Is.EqualTo(new[]
            {
                ("Door (1)", 1), ("Hit", 1), ("step", 2), ("Track 1", 1), ("Track 2", 1)
            }));
            Assert.That(Get("step").clips.Select(clip => clip.name), Is.EqualTo(new[] { "step_01", "step_02" }));

            Undo.PerformUndo();
            Assert.That(SoundAssets.SoundsOf(group), Is.Empty);
        }

        [Test]
        public void Sound_DoesNotPullInTheClipsOfItsGroup()
        {
            CreateClip("A");
            CreateClip("B");
            Import("sound,clips\nG/A,@/A.wav\nG/B,@/B.wav");
            Object[] dependencies = EditorUtility.CollectDependencies(new Object[] { Get("A") });
            Assert.That(dependencies.OfType<AudioClip>().Select(clip => clip.name), Is.EqualTo(new[] { "A" }));
        }

        [Test]
        public void DuplicatedGroup_HasItsOwnSounds()
        {
            Import("sound\nG/A");
            AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(Get("A")), $"{_folder}/Copy.asset");
            var copy = AssetDatabase.LoadAssetAtPath<SoundGroup>($"{_folder}/Copy.asset");
            Assert.That(SoundAssets.SoundsOf(copy).Single().group, Is.SameAs(copy));
        }

        [Test]
        public void Import_CreatesAndExportsWithoutChanges()
        {
            CreateClip("a,b");
            CreateClip("c");
            Import("sound,clips,volume,pitch,loop,range,cooldown,limit\n" +
                   "G/Hit,\"@/a,b.wav|@/c.wav\",0.8,0.9-1.1,,6,,2\n" +
                   "G/Rain,,,,true,,,");

            Sound hit = Get("Hit");
            Assert.That((hit.clips.Count, hit.volume, hit.pitch), Is.EqualTo((2, 0.8f, new Vector2(0.9f, 1.1f))));
            Assert.That((hit.Range, hit.Limit, hit.overrides), Is.EqualTo((6f, 2, SoundOverrides.Range | SoundOverrides.Limit)));
            Assert.That(Get("Rain").loop);

            string csv = SoundTable.Export(_group);
            Assert.That(SoundTable.Import(csv, folder: _folder), Is.Empty);
        }

        [Test]
        public void Import_MissingColumnsStayAndEmptySettingsUseTheGroup()
        {
            Import("sound,volume,range\nG/Hit,0.5,6");
            Import("sound,range\nG/Hit,");
            Assert.That((Get("Hit").volume, Get("Hit").overrides), Is.EqualTo((0.5f, SoundOverrides.None)));

            SoundAutomation.SetGroup(_group, range: 12f, limit: 1);
            Assert.That((Get("Hit").Range, Get("Hit").Limit), Is.EqualTo((12f, 1)));
        }

        [Test]
        public void Import_SwapsNamesById()
        {
            Import("sound,volume\nG/A,0.1\nG/B,0.2");
            string csv = SoundTable.Export(_group).Replace($"{_group}/A", "#").Replace($"{_group}/B", $"{_group}/A").Replace("#", $"{_group}/B");
            Assert.That(SoundTable.Import(csv, folder: _folder).Select(change => change.action), Is.All.EqualTo("rename"));
            Assert.That((Get("A").volume, Get("B").volume), Is.EqualTo((0.2f, 0.1f)));
        }

        [Test]
        public void Import_ReportsEveryProblemAndChangesNothing()
        {
            Import("sound,volume\nG/A,0.1");
            var error = Assert.Throws<ArgumentException>(() => Import(
                "sound,clips,volume,pitch,loop,limit,id\n" +
                "G/New,,,,,,\n" +
                "G/B,Assets/nothing.wav,,,,,\n" +
                "G/C,,2,,,,\n" +
                "G/D,,,1.2-0.8,,,\n" +
                "G/E,,,,yes,,\n" +
                "G/F,,,,,1.5,\n" +
                "G/H,,,,,,12345\n" +
                "G/New,,,,,,\n" +
                "NoGroup,,,,,,\n"));
            for (int line = 3; line <= 10; line++)
                Assert.That(error.Message, Does.Contain($"Line {line}:"));
            Assert.That(error.Message, Does.Not.Contain("Line 2:"));
            Assert.That(SoundAssets.SoundsOf(SoundAutomation.FindGroup(_group)).Count(), Is.EqualTo(1));
        }

        [Test]
        public void Assign_ChecksTheFieldAndSavesAssets()
        {
            Import("sound\nG/Hit");
            string path = $"{_folder}/Holder.asset";
            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<SoundHolder>(), path);

            SoundAutomation.Assign(path, null, "hit", $"{_group}/Hit");
            Assert.That(SoundAutomation.FindReferences($"{_group}/Hit"), Is.EqualTo(new[] { path }));
            Assert.Throws<ArgumentException>(() => SoundAutomation.Assign(path, null, "other", $"{_group}/Hit"));
            Assert.Throws<ArgumentException>(() => SoundAutomation.Assign(path, null, "hit", $"{_group}/Nothing"));

            SoundAutomation.Delete($"{_group}/Hit");
            Assert.That(ReferenceScanner.Scan(new[] { path }).FilesWithMissingSounds, Is.EqualTo(new[] { path }));
        }

        [Test]
        public void EditMode_DoesNotPlay()
        {
            Import("sound\nG/Hit");
            Assert.That(Get("Hit").Play().IsPlaying, Is.False);
            Assert.That(Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None), Is.Empty);
            Assert.Throws<ArgumentException>(() => SoundAutomation.Play($"{_group}/Hit"));
        }

        [Test]
        public void Inspectors_CanBeCreated()
        {
            Import("sound\nG/Hit");
            foreach (Object target in new Object[] { Get("Hit"), Get("Hit").group })
            {
                UnityEditor.Editor editor = UnityEditor.Editor.CreateEditor(target);
                Assert.That(editor.CreateInspectorGUI().childCount, Is.GreaterThan(0));
                Object.DestroyImmediate(editor);
            }
        }

        [Test]
        public void Preview_IsSupported() => Assert.That(SoundPreview.IsSupported);

        [TestCase("Hit Sound", "Hit")]
        [TestCase("Sound", "Sound")]
        [TestCase("Element 0", "NewSound")]
        public void SuggestName_UsesFieldLabel(string label, string expected) => Assert.That(SoundDrawer.SuggestName(label), Is.EqualTo(expected));

        [Test]
        public void EveryResult_HasADescription()
        {
            Import("sound\nG/Hit");
            foreach (SoundResult result in Enum.GetValues(typeof(SoundResult)))
                Assert.That(SoundMonitor.Describe(new SoundLogEntry(Get("Hit"), result, null, null)), Is.Not.Empty);
        }
    }
}
