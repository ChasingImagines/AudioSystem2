using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Yasin.AudioSystem2.Editor
{
    /// <summary>
    /// Text-based access to sounds for scripts, command-line tools and AI agents. Sounds are created and changed through
    /// <see cref="SoundTable"/>.
    /// </summary>
    /// <remarks>
    /// Sounds are addressed as "Group/Sound". If two groups share a name, use the asset path instead, such as
    /// "Assets/Audio/Player.asset/Hit". Invalid input throws <see cref="ArgumentException"/> with a message that says
    /// how to correct it.
    /// </remarks>
    public static class SoundAutomation
    {
        public const string DefaultFolder = "Assets/AudioSystem";

        [Serializable]
        public sealed class GroupInfo
        {
            public string group;
            public float volume;
            public float range;
            public float cooldown;
            public int limit;
            public bool playWhilePaused;
            public int sounds;
            public string asset;
        }

        [Serializable]
        public sealed class MonitorEntry
        {
            /// <summary>"playing" for sounds that play right now, otherwise "recent", newest first.</summary>
            public string state;
            public string sound;
            /// <summary>What happened, and why a sound was not heard.</summary>
            public string result;
            public string where;
            public string time;
        }

        public static List<GroupInfo> Groups() => SoundAssets.Groups.Select(Describe).ToList();

        /// <summary>Changes the settings a group shares with its sounds, and creates the group if needed. Null leaves a setting unchanged.</summary>
        public static GroupInfo SetGroup(string name, float? volume = null, float? range = null, float? cooldown = null, int? limit = null,
            bool? playWhilePaused = null, string folder = DefaultFolder)
        {
            Check("volume", volume, 0f, 1f);
            Check("range", range, 0.1f, 100000f);
            Check("cooldown", cooldown, 0f, 100000f);
            Check("limit", limit, 0f, 100000f);

            SoundGroup group = FindGroup(name);
            if (group == null)
            {
                CheckNewGroup(name, folder);
                group = CreateGroup(name, folder);
            }

            Undo.RecordObject(group, "Change Sound Group");
            group.volume = volume ?? group.volume;
            group.settings.range = range ?? group.settings.range;
            group.settings.cooldown = cooldown ?? group.settings.cooldown;
            group.settings.limit = limit ?? group.settings.limit;
            group.playWhilePaused = playWhilePaused ?? group.playWhilePaused;
            SoundAssets.Save(group);
            return Describe(group);
        }

        /// <summary>Deletes a sound. Check <see cref="FindReferences"/> first; fields that use it become missing.</summary>
        public static void Delete(string sound) => SoundAssets.RemoveSound(Find(sound));

        /// <summary>Plays a sound without a position in play mode.</summary>
        public static void Play(string sound)
        {
            Sound target = Find(sound);
            RequirePlayMode();
            target.Play();
        }

        /// <summary>What plays now and what happened to recent sounds. Shows why a sound was not heard.</summary>
        public static List<MonitorEntry> Monitor(string search = null)
        {
            RequirePlayMode();
            MonitorEntry Convert(string state, SoundMonitor.Row row) => new MonitorEntry
            {
                state = state, sound = row.Name, result = row.Result, where = row.Place, time = row.Time
            };
            return SoundMonitor.Playing().Select(row => Convert("playing", row))
                .Concat(SoundMonitor.Recent().Select(row => Convert("recent", row)))
                .Where(entry => string.IsNullOrEmpty(search) || entry.sound.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0)
                .ToList();
        }

        /// <summary>
        /// Assigns a sound to a field. Objects in open scenes are changed but not saved, assets are saved.
        /// </summary>
        /// <param name="target">Name or hierarchy path of a GameObject, or the path of a prefab or ScriptableObject.</param>
        /// <param name="component">Class name of the component. Leave out for a ScriptableObject.</param>
        /// <param name="field">Serialized field name, such as "hit" or "steps.Array.data[0]".</param>
        public static void Assign(string target, string component, string field, string sound)
        {
            Sound value = Find(sound);
            Object owner = FindOwner(target, component);
            var serialized = new SerializedObject(owner);
            SerializedProperty property = serialized.FindProperty(field);
            if (property == null || property.type != $"PPtr<${nameof(Sound)}>")
                throw new ArgumentException($"{owner.GetType().Name} has no serialized field '{field}' of type {nameof(Sound)}.");

            property.objectReferenceValue = value;
            serialized.ApplyModifiedProperties();
            if (EditorUtility.IsPersistent(owner))
                AssetDatabase.SaveAssetIfDirty(owner);
        }

        /// <summary>Paths of the saved scenes, prefabs and assets that use a sound.</summary>
        public static List<string> FindReferences(string sound)
        {
            Sound target = Find(sound);
            ReferenceScanner.Report report = ReferenceScanner.ScanProject();
            return report != null
                ? report.Usages[target].ToList()
                : throw new OperationCanceledException("The search was cancelled.");
        }

        private static Object FindOwner(string target, string component)
        {
            Object asset = target.StartsWith("Assets/", StringComparison.Ordinal) ? AssetDatabase.LoadMainAssetAtPath(target) : null;
            if (asset is ScriptableObject)
                return asset;

            GameObject gameObject = asset as GameObject;
            if (gameObject == null)
                gameObject = GameObject.Find(target);
            if (gameObject == null)
                throw new ArgumentException($"No active GameObject '{target}' in the open scenes, and no prefab or ScriptableObject at that path.");

            Component owner = gameObject.GetComponents<Component>().FirstOrDefault(candidate => candidate != null
                && (candidate.GetType().Name == component || candidate.GetType().FullName == component));
            return owner != null ? owner : throw new ArgumentException($"'{target}' has no component '{component}'.");
        }

        private static GroupInfo Describe(SoundGroup group) => new GroupInfo
        {
            group = group.name,
            volume = group.volume,
            range = group.settings.range,
            cooldown = group.settings.cooldown,
            limit = group.settings.limit,
            playWhilePaused = group.playWhilePaused,
            sounds = SoundAssets.SoundsOf(group).Count(),
            asset = AssetDatabase.GetAssetPath(group)
        };

        private static void RequirePlayMode()
        {
            if (!Application.isPlaying)
                throw new ArgumentException("Sounds only play in play mode.");
        }

        private static void Check(string name, float? value, float min, float max)
        {
            if (value.HasValue && !(value >= min && value <= max))
                throw new ArgumentException($"The {name} must be between {min} and {max}.");
        }

        private static Sound Find(string sound)
        {
            (string groupName, string name) = SplitName(sound);
            SoundGroup group = FindGroup(groupName);
            Sound match = group != null ? SoundAssets.SoundsOf(group).FirstOrDefault(candidate => candidate.name == name) : null;
            if (match != null)
                return match;

            string[] existing = SoundAssets.Groups.SelectMany(SoundAssets.SoundsOf).Select(SoundAssets.DisplayName).ToArray();
            string[] similar = existing.Where(candidate => candidate.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0).ToArray();
            string list = string.Join(", ", (similar.Length > 0 ? similar : existing).Take(20));
            throw new ArgumentException($"No sound '{sound}'. {(list.Length > 0 ? $"Existing: {list}" : "The project has no sounds yet")}.");
        }

        /// <summary>Finds a group by name or asset path. Returns null if there is none.</summary>
        internal static SoundGroup FindGroup(string name)
        {
            SoundGroup[] matches = SoundAssets.Groups
                .Where(group => group.name == name || AssetDatabase.GetAssetPath(group) == name)
                .ToArray();
            if (matches.Length > 1)
                throw new ArgumentException($"Several groups are named '{name}'. Use one of these paths: {string.Join(", ", matches.Select(AssetDatabase.GetAssetPath))}.");
            return matches.FirstOrDefault();
        }

        internal static void CheckNewGroup(string name, string folder)
        {
            if (string.IsNullOrWhiteSpace(name) || name.Contains("/"))
                throw new ArgumentException($"No sound group at '{name}'.");
            if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                throw new ArgumentException($"'{name}' cannot be used as a file name.");

            string[] parts = FolderParts(folder);
            if (parts[0] != "Assets" || parts.Any(part => part.Length == 0 || part == "." || part == ".."))
                throw new ArgumentException($"The folder must be inside Assets, not '{folder}'.");
        }

        internal static SoundGroup CreateGroup(string name, string folder)
        {
            string current = "Assets";
            foreach (string part in FolderParts(folder).Skip(1))
            {
                string next = $"{current}/{part}";
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(current, part);
                current = next;
            }
            return SoundAssets.CreateGroup($"{current}/{name}.asset");
        }

        internal static (string group, string sound) SplitName(string name)
        {
            int slash = (name ?? string.Empty).LastIndexOf('/');
            string sound = slash > 0 ? name.Substring(slash + 1) : string.Empty;
            if (string.IsNullOrWhiteSpace(sound) || sound != sound.Trim())
                throw new ArgumentException($"Expected 'Group/Sound', not '{name}'.");
            return (name.Substring(0, slash), sound);
        }

        private static string[] FolderParts(string folder) =>
            (folder ?? DefaultFolder).Replace('\\', '/').TrimEnd('/').Split('/');
    }
}
