using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;

namespace Yasin.AudioSystem2.Editor
{
    /// <summary>
    /// Finds sound references by reading saved YAML files, so closed scenes are covered and nothing has to be loaded.
    /// Requires the default "Force Text" asset serialization.
    /// </summary>
    internal static class ReferenceScanner
    {
        internal sealed class Report
        {
            /// <summary>Every sound in the project with the paths of the files that use it.</summary>
            public readonly Dictionary<Sound, SortedSet<string>> Usages = new Dictionary<Sound, SortedSet<string>>();

            /// <summary>Files that reference a sound which no longer exists.</summary>
            public readonly SortedSet<string> FilesWithMissingSounds = new SortedSet<string>(StringComparer.Ordinal);
        }

        // Unity wraps long lines, so the two parts may be separated by a line break.
        private static readonly Regex s_reference = new Regex(
            @"fileID:\s(-?\d+),\s+guid:\s([0-9a-f]{32})", RegexOptions.Compiled | RegexOptions.CultureInvariant);

        private static readonly HashSet<string> s_extensions =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".unity", ".prefab", ".asset" };

        /// <summary>Returns null if the user cancels.</summary>
        public static Report ScanProject()
        {
            string[] files = Directory.EnumerateFiles("Assets", "*", SearchOption.AllDirectories)
                .Where(path => s_extensions.Contains(Path.GetExtension(path)))
                .Select(path => path.Replace('\\', '/'))
                .ToArray();

            try
            {
                // Short searches finish without flashing a progress bar.
                Stopwatch elapsed = Stopwatch.StartNew();
                return Scan(files, (done, path) => elapsed.ElapsedMilliseconds > 500
                    && EditorUtility.DisplayCancelableProgressBar(
                        "Searching sound references", path, (float)done / files.Length));
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        internal static Report Scan(IReadOnlyList<string> files, Func<int, string, bool> reportProgress = null)
        {
            var report = new Report();
            var groups = new Dictionary<string, Dictionary<long, Sound>>(StringComparer.Ordinal);

            foreach (SoundGroup group in SoundAssets.Groups)
            {
                var sounds = new Dictionary<long, Sound>();
                foreach (Sound sound in SoundAssets.SoundsOf(group))
                {
                    report.Usages[sound] = new SortedSet<string>(StringComparer.Ordinal);
                    if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(sound, out string _, out long fileId))
                        sounds[fileId] = sound;
                }

                // The group asset itself stays a valid target.
                if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(group, out string guid, out long groupId))
                {
                    sounds[groupId] = null;
                    groups[guid] = sounds;
                }
            }

            for (int i = 0; i < files.Count; i++)
            {
                if (i % 50 == 0 && reportProgress != null && reportProgress(i, files[i]))
                    return null;

                if (!IsYaml(files[i]))
                    continue;

                foreach ((string guid, long fileId) in ParseReferences(File.ReadAllText(files[i])))
                {
                    if (!groups.TryGetValue(guid, out Dictionary<long, Sound> sounds))
                        continue;

                    if (!sounds.TryGetValue(fileId, out Sound sound))
                        report.FilesWithMissingSounds.Add(files[i]);
                    else if (sound != null)
                        report.Usages[sound].Add(files[i]);
                }
            }
            return report;
        }

        internal static IEnumerable<(string guid, long fileId)> ParseReferences(string yaml)
        {
            for (Match match = s_reference.Match(yaml); match.Success; match = match.NextMatch())
            {
                if (long.TryParse(match.Groups[1].Value, out long fileId))
                    yield return (match.Groups[2].Value, fileId);
            }
        }

        private static bool IsYaml(string path)
        {
            using FileStream stream = File.OpenRead(path);
            return stream.ReadByte() == '%' && stream.ReadByte() == 'Y';
        }
    }
}
