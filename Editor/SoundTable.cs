using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Yasin.AudioSystem2.Editor
{
    /// <summary>
    /// Reads and writes sounds as CSV, one per line, for creating and editing many at once.
    /// </summary>
    /// <remarks>
    /// Columns are sound, clips, volume, pitch, loop, range, cooldown, limit and id, in any order. Only sound is required.
    /// Clips are asset paths separated by |. An empty range, cooldown or limit uses the value of the group.
    /// Rows with an id are matched by it, so changing their name renames the sound. Sounds missing from the table are kept.
    /// </remarks>
    public static class SoundTable
    {
        [Serializable]
        public sealed class Change
        {
            /// <summary>"create", "update" or "rename".</summary>
            public string action;
            public string sound;
            /// <summary>Previous name for a rename, otherwise null.</summary>
            public string from;
        }

        private sealed class Row
        {
            public int Line;
            public Sound Existing;
            public string Group;
            public string Name;
            public List<AudioClip> Clips;
            public float? Volume;
            public Vector2? Pitch;
            public bool? Loop;
            /// <summary>For each setting null if unchanged, otherwise whether the sound has its own value.</summary>
            public bool? OwnRange, OwnCooldown, OwnLimit;
            public SoundSettings Settings;

            public string FullName => $"{Group}/{Name}";
            public bool IsRenamed => Existing != null && Existing.name != Name;
        }

        private static readonly string[] s_columns = { "sound", "clips", "volume", "pitch", "loop", "range", "cooldown", "limit", "id" };

        public static string Export(string search = null)
        {
            var csv = new StringBuilder(string.Join(",", s_columns)).Append('\n');
            foreach (SoundGroup group in SoundAssets.Groups)
            {
                string groupName = SoundAssets.Groups.Count(other => other.name == group.name) > 1 ? AssetDatabase.GetAssetPath(group) : group.name;
                foreach (Sound sound in SoundAssets.SoundsOf(group))
                {
                    string name = $"{groupName}/{sound.name}";
                    if (!string.IsNullOrEmpty(search) && name.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0)
                        continue;

                    string[] cells =
                    {
                        name,
                        string.Join("|", sound.clips.Where(clip => clip != null).Select(AssetDatabase.GetAssetPath)),
                        Format(sound.volume),
                        sound.pitch.x == sound.pitch.y ? Format(sound.pitch.x) : $"{Format(sound.pitch.x)}-{Format(sound.pitch.y)}",
                        sound.loop ? "true" : "false",
                        Has(sound, SoundOverrides.Range) ? Format(sound.settings.range) : string.Empty,
                        Has(sound, SoundOverrides.Cooldown) ? Format(sound.settings.cooldown) : string.Empty,
                        Has(sound, SoundOverrides.Limit) ? Format(sound.settings.limit) : string.Empty,
                        IdOf(sound)
                    };
                    csv.Append(string.Join(",", cells.Select(Csv.Escape))).Append('\n');
                }
            }
            return csv.ToString();
        }

        /// <summary>Writes the table with a byte order mark, which Excel needs to recognize UTF-8.</summary>
        public static void ExportFile(string path, string search = null) =>
            File.WriteAllText(path, Export(search), new UTF8Encoding(true));

        /// <summary>Applies a table. Nothing changes if any row is invalid; the exception then lists every problem.</summary>
        /// <param name="csv">The table. Commas, semicolons and tabs are recognized as separators.</param>
        /// <param name="dryRun">Only check the table and return the changes it would make.</param>
        /// <param name="folder">Where to save groups that have to be created.</param>
        /// <returns>The rows that differ from the project.</returns>
        public static List<Change> Import(string csv, bool dryRun = false, string folder = SoundAutomation.DefaultFolder)
        {
            List<Row> rows = ReadRows(csv, folder).Where(HasChanges).ToList();
            List<Change> changes = rows.Select(row => new Change
            {
                action = row.Existing == null ? "create" : row.IsRenamed ? "rename" : "update",
                sound = row.FullName,
                from = row.IsRenamed ? SoundAssets.DisplayName(row.Existing) : null
            }).ToList();

            if (!dryRun && rows.Count > 0)
                SoundAssets.Batch(() => Apply(rows, folder));
            return changes;
        }

        private static void Apply(List<Row> rows, string folder)
        {
            // Two steps, so that sounds can swap names.
            List<Row> renamed = rows.Where(row => row.IsRenamed).ToList();
            foreach (Row row in renamed)
                SoundAssets.RenameSound(row.Existing, Guid.NewGuid().ToString("N"));
            foreach (Row row in renamed)
                SoundAssets.RenameSound(row.Existing, row.Name);

            foreach (Row row in rows)
            {
                Sound sound = row.Existing;
                if (sound == null)
                    sound = SoundAssets.AddSound(SoundAutomation.FindGroup(row.Group) ?? SoundAutomation.CreateGroup(row.Group, folder), row.Name);
                Undo.RecordObject(sound, "Import Sounds");

                if (row.Clips != null)
                    sound.clips = row.Clips;
                sound.volume = row.Volume ?? sound.volume;
                sound.pitch = row.Pitch ?? sound.pitch;
                sound.loop = row.Loop ?? sound.loop;
                if (row.OwnRange == true)
                    sound.settings.range = row.Settings.range;
                if (row.OwnCooldown == true)
                    sound.settings.cooldown = row.Settings.cooldown;
                if (row.OwnLimit == true)
                    sound.settings.limit = row.Settings.limit;
                sound.overrides = Overrides(row, sound.overrides);
                EditorUtility.SetDirty(sound);
                SoundAssets.Save(sound.group);
            }
        }

        private static bool HasChanges(Row row)
        {
            Sound sound = row.Existing;
            if (sound == null || row.IsRenamed)
                return true;
            return (row.Clips != null && !row.Clips.SequenceEqual(sound.clips))
                   || (row.Volume ?? sound.volume) != sound.volume
                   || (row.Pitch ?? sound.pitch) != sound.pitch
                   || (row.Loop ?? sound.loop) != sound.loop
                   || Overrides(row, sound.overrides) != sound.overrides
                   || (row.OwnRange == true && row.Settings.range != sound.settings.range)
                   || (row.OwnCooldown == true && row.Settings.cooldown != sound.settings.cooldown)
                   || (row.OwnLimit == true && row.Settings.limit != sound.settings.limit);
        }

        private static SoundOverrides Overrides(Row row, SoundOverrides current)
        {
            void Set(bool? own, SoundOverrides setting)
            {
                if (own.HasValue)
                    current = own.Value ? current | setting : current & ~setting;
            }

            Set(row.OwnRange, SoundOverrides.Range);
            Set(row.OwnCooldown, SoundOverrides.Cooldown);
            Set(row.OwnLimit, SoundOverrides.Limit);
            return current;
        }

        private static List<Row> ReadRows(string csv, string folder)
        {
            List<(int line, List<string> cells)> records = Csv.Parse(csv ?? string.Empty);
            if (records.Count == 0)
                throw new ArgumentException($"The table is empty. Expected the header {string.Join(",", s_columns)}.");

            List<string> header = records[0].cells.Select(cell => cell.Trim().ToLowerInvariant()).ToList();
            if (header.Any(column => !s_columns.Contains(column)) || !header.Contains("sound") || header.Distinct().Count() != header.Count)
                throw new ArgumentException($"The first line must name the columns, using {string.Join(", ", s_columns)}. 'sound' is required.");

            var rows = new List<Row>();
            var errors = new List<string>();
            foreach ((int line, List<string> cells) in records.Skip(1))
            {
                try
                {
                    if (cells.Count != header.Count)
                        throw new ArgumentException($"Expected {header.Count} cells but found {cells.Count}. Put cells that contain separators in quotes.");

                    string Cell(string column)
                    {
                        int index = header.IndexOf(column);
                        return index < 0 ? null : cells[index].Trim();
                    }
                    rows.Add(ReadRow(line, Cell, folder));
                }
                catch (ArgumentException exception)
                {
                    errors.Add($"Line {line}: {exception.Message}");
                }
            }

            FindConflicts(rows, errors);
            if (errors.Count > 0)
                throw new ArgumentException($"Nothing was changed.\n{string.Join("\n", errors)}");
            return rows;
        }

        private static Row ReadRow(int line, Func<string, string> cell, string folder)
        {
            (string groupName, string name) = SoundAutomation.SplitName(cell("sound"));
            var row = new Row { Line = line, Group = groupName, Name = name };
            SoundGroup group = SoundAutomation.FindGroup(groupName);
            string id = cell("id");

            if (group == null)
            {
                SoundAutomation.CheckNewGroup(groupName, folder);
                if (!string.IsNullOrEmpty(id))
                    throw new ArgumentException($"No sound group '{groupName}'. Sounds cannot move to another group; leave the id empty for new sounds.");
            }
            else if (string.IsNullOrEmpty(id))
            {
                row.Existing = SoundAssets.SoundsOf(group).FirstOrDefault(sound => sound.name == name);
            }
            else
            {
                row.Existing = SoundAssets.SoundsOf(group).FirstOrDefault(sound => IdOf(sound) == id);
                if (row.Existing == null)
                    throw new ArgumentException($"'{groupName}' has no sound with the id '{id}'. Leave the id empty for new sounds.");
            }

            string clips = cell("clips");
            if (!string.IsNullOrEmpty(clips))
                row.Clips = clips.Split('|').Select(path => FindClip(path.Trim())).ToList();

            row.Volume = ReadNumber(cell("volume"), "volume", 0f, 1f);
            row.Pitch = ReadPitch(cell("pitch"));
            row.Loop = ReadLoop(cell("loop"));

            row.Settings.range = ReadSetting(cell("range"), "range", 0.1f, ref row.OwnRange);
            row.Settings.cooldown = ReadSetting(cell("cooldown"), "cooldown", 0f, ref row.OwnCooldown);
            float limit = ReadSetting(cell("limit"), "limit", 0f, ref row.OwnLimit);
            if (limit != Mathf.Floor(limit))
                throw new ArgumentException($"The limit must be a whole number, not {Format(limit)}.");
            row.Settings.limit = (int)limit;
            return row;
        }

        private static AudioClip FindClip(string path)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            return clip != null ? clip : throw new ArgumentException($"No audio clip at '{path}'. Expected a path such as Assets/Audio/Hit.wav.");
        }

        private static float ReadSetting(string cell, string name, float min, ref bool? isOwn)
        {
            if (cell == null)
                return 0f;
            float? value = ReadNumber(cell, name, min, 100000f);
            isOwn = value.HasValue;
            return value ?? 0f;
        }

        private static float? ReadNumber(string cell, string name, float min, float max)
        {
            if (string.IsNullOrEmpty(cell))
                return null;
            if (!float.TryParse(cell, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out float value) || value < min || value > max)
                throw new ArgumentException($"'{cell}' is not a valid {name}. Expected a number from {Format(min)} to {Format(max)} such as 0.5.");
            return value;
        }

        private static Vector2? ReadPitch(string cell)
        {
            if (string.IsNullOrEmpty(cell))
                return null;
            string[] parts = cell.Split('-');
            float? min = ReadNumber(parts[0], "pitch", 0.1f, 3f);
            float? max = parts.Length == 2 ? ReadNumber(parts[1], "pitch", 0.1f, 3f) : min;
            if (parts.Length > 2 || !min.HasValue || !max.HasValue || max < min)
                throw new ArgumentException($"'{cell}' is not a valid pitch. Expected 1, or a range such as 0.9-1.1.");
            return new Vector2(min.Value, max.Value);
        }

        private static bool? ReadLoop(string cell)
        {
            switch (cell)
            {
                case null:
                case "":
                    return null;
                case "true":
                    return true;
                case "false":
                    return false;
                default:
                    throw new ArgumentException($"'{cell}' is not a valid loop value. Use true or false.");
            }
        }

        private static void FindConflicts(List<Row> rows, List<string> errors)
        {
            foreach (IGrouping<Sound, Row> same in rows.Where(row => row.Existing != null).GroupBy(row => row.Existing))
            {
                foreach (Row row in same.Skip(1))
                    errors.Add($"Line {row.Line}: '{SoundAssets.DisplayName(row.Existing)}' is already listed on line {same.First().Line}.");
            }

            var listed = new HashSet<Sound>(rows.Select(row => row.Existing).Where(sound => sound != null));
            var names = new HashSet<(object group, string name)>(SoundAssets.Groups
                .SelectMany(SoundAssets.SoundsOf)
                .Where(sound => !listed.Contains(sound))
                .Select(sound => ((object)sound.group, sound.name)));

            foreach (Row row in rows)
            {
                object group = (object)SoundAutomation.FindGroup(row.Group) ?? row.Group;
                if (!names.Add((group, row.Name)))
                    errors.Add($"Line {row.Line}: '{row.FullName}' is used by more than one sound.");
            }
        }

        private static bool Has(Sound sound, SoundOverrides setting) => (sound.overrides & setting) != 0;

        private static string IdOf(Sound sound) =>
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(sound, out string _, out long id) ? id.ToString(CultureInfo.InvariantCulture) : string.Empty;

        private static string Format(float value) => value.ToString("0.####", CultureInfo.InvariantCulture);
    }
}
