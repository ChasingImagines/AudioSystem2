using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace Yasin.AudioSystem2.Editor
{
    /// <summary>All asset operations on sound groups. Every change made to sounds here supports Undo.</summary>
    internal static class SoundAssets
    {
        /// <summary>Longer clips are music or ambience, where a number in the name means another piece and not a variation.</summary>
        private const float LongestVariation = 10f;

        private static readonly Regex s_variationNumber = new Regex(@"[\s_-]*\(?\d+\)?$", RegexOptions.CultureInvariant);

        private static List<SoundGroup> s_groups;
        private static HashSet<SoundGroup> s_batch;

        /// <summary>Raised after groups or sounds were added, removed or renamed.</summary>
        public static event Action Changed;

        /// <summary>All groups in the project, sorted by name.</summary>
        public static IReadOnlyList<SoundGroup> Groups
        {
            get
            {
                if (s_groups == null || s_groups.Any(group => group == null))
                {
                    s_groups = AssetDatabase.FindAssets($"t:{nameof(SoundGroup)}")
                        .Select(AssetDatabase.GUIDToAssetPath)
                        .Distinct()
                        .Select(AssetDatabase.LoadAssetAtPath<SoundGroup>)
                        .Where(group => group != null)
                        .OrderBy(group => group.name, StringComparer.OrdinalIgnoreCase)
                        .ToList();
                }
                return s_groups;
            }
        }

        public static IEnumerable<Sound> SoundsOf(SoundGroup group) => AssetDatabase
            .LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(group))
            .OfType<Sound>()
            .OrderBy(sound => sound.name, StringComparer.OrdinalIgnoreCase);

        public static string DisplayName(Sound sound) => sound.group != null ? $"{sound.group.name}/{sound.name}" : sound.name;

        public static void NotifyChanged()
        {
            s_groups = null;
            if (s_batch == null)
                Changed?.Invoke();
        }

        /// <summary>Runs many changes as one: files are saved once and a single Undo step reverts them.</summary>
        public static void Batch(Action changes)
        {
            if (s_batch != null)
            {
                changes();
                return;
            }

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            s_batch = new HashSet<SoundGroup>();
            try
            {
                changes();
            }
            finally
            {
                HashSet<SoundGroup> changed = s_batch;
                s_batch = null;
                foreach (SoundGroup group in changed)
                    AssetDatabase.SaveAssetIfDirty(group);
                Undo.CollapseUndoOperations(undoGroup);
                NotifyChanged();
            }
        }

        /// <summary>Asks for a location and creates a group there. Returns null if cancelled.</summary>
        public static SoundGroup CreateGroupWithDialog()
        {
            string path = EditorUtility.SaveFilePanelInProject(
                "Create Sound Group", "NewSounds", "asset", "Choose where to save the sound group.");
            return string.IsNullOrEmpty(path) ? null : CreateGroup(path);
        }

        public static SoundGroup CreateGroup(string path)
        {
            var group = ScriptableObject.CreateInstance<SoundGroup>();
            AssetDatabase.CreateAsset(group, AssetDatabase.GenerateUniqueAssetPath(path));
            NotifyChanged();
            return group;
        }

        public static Sound AddSound(SoundGroup group, string name, IEnumerable<AudioClip> clips = null)
        {
            var sound = ScriptableObject.CreateInstance<Sound>();
            sound.name = UniqueName(group, name, null);
            sound.group = group;
            sound.settings = group.settings;
            sound.clips.AddRange(clips ?? Enumerable.Empty<AudioClip>());

            AssetDatabase.AddObjectToAsset(sound, group);
            Undo.RegisterCreatedObjectUndo(sound, "Add Sound");
            Save(group);
            return sound;
        }

        /// <summary>
        /// Adds a sound for every clip. Short clips whose names differ only in a number at the end, such as step_01 and
        /// step_02, become variations of one sound.
        /// </summary>
        public static List<Sound> AddFromClips(SoundGroup group, IEnumerable<AudioClip> clips)
        {
            var sounds = new List<Sound>();
            Batch(() =>
            {
                foreach (IGrouping<string, AudioClip> variations in clips.OrderBy(clip => clip.name, StringComparer.OrdinalIgnoreCase).GroupBy(SoundName))
                    sounds.Add(AddSound(group, variations.Count() > 1 ? variations.Key : variations.First().name, variations));
            });
            return sounds;
        }

        private static string SoundName(AudioClip clip)
        {
            string name = clip.length < LongestVariation ? s_variationNumber.Replace(clip.name, string.Empty) : clip.name;
            return name.Length > 0 ? name : clip.name;
        }

        public static void RenameSound(Sound sound, string newName)
        {
            string uniqueName = UniqueName(sound.group, newName, sound);
            if (uniqueName == sound.name)
                return;

            Undo.RecordObject(sound, "Rename Sound");
            sound.name = uniqueName;
            EditorUtility.SetDirty(sound);
            Save(sound.group);
        }

        public static void RemoveSound(Sound sound)
        {
            SoundGroup group = sound.group;
            Undo.SetCurrentGroupName("Delete Sound");
            Undo.DestroyObjectImmediate(sound);
            Save(group);
        }

        public static void Save(SoundGroup group)
        {
            EditorUtility.SetDirty(group);
            if (s_batch != null)
            {
                s_batch.Add(group);
                return;
            }

            AssetDatabase.SaveAssetIfDirty(group);
            NotifyChanged();
        }

        private static string UniqueName(SoundGroup group, string requested, Sound self)
        {
            string trimmed = (requested ?? string.Empty).Trim().Replace('/', '-');
            string[] taken = SoundsOf(group).Where(sound => sound != self).Select(sound => sound.name).ToArray();
            return ObjectNames.GetUniqueName(taken, trimmed.Length > 0 ? trimmed : "NewSound");
        }

        private const string CreateFromClipsMenu = "Assets/Create/AudioSystem 2/Sounds from Selected Clips";

        /// <summary>Uses the group in the folder of the clips, or creates one named after the folder.</summary>
        [MenuItem(CreateFromClipsMenu)]
        private static void CreateFromSelectedClips()
        {
            AudioClip[] clips = Selection.GetFiltered<AudioClip>(SelectionMode.Assets);
            string folder = Path.GetDirectoryName(AssetDatabase.GetAssetPath(clips[0])).Replace('\\', '/');
            SoundGroup group = Groups.FirstOrDefault(candidate =>
                                   Path.GetDirectoryName(AssetDatabase.GetAssetPath(candidate)).Replace('\\', '/') == folder)
                               ?? CreateGroup($"{folder}/{Path.GetFileName(folder)}.asset");
            AddFromClips(group, clips);
            Selection.activeObject = group;
            EditorGUIUtility.PingObject(group);
        }

        [MenuItem(CreateFromClipsMenu, true)]
        private static bool CanCreateFromSelectedClips() => Selection.GetFiltered<AudioClip>(SelectionMode.Assets).Length > 0;

        private sealed class Postprocessor : AssetPostprocessor
        {
            private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
            {
                if (moved.Length > 0 || deleted.Length > 0
                    || imported.Any(path => path.EndsWith(".asset", StringComparison.OrdinalIgnoreCase)
                                            && AssetDatabase.GetMainAssetTypeAtPath(path) == typeof(SoundGroup)))
                    EditorApplication.delayCall += NotifyChanged;
            }
        }

        [InitializeOnLoadMethod]
        private static void Initialize() => Undo.undoRedoPerformed += NotifyChanged;
    }
}
