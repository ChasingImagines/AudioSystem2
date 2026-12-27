using System;
using System.Collections.Generic;
using System.IO;
using Unity.Pipeline.Commands;

namespace Yasin.AudioSystem2.Editor
{
    /// <summary>
    /// Exposes <see cref="SoundTable"/> and <see cref="SoundAutomation"/> to the Unity CLI and its MCP server.
    /// Compiled only when com.unity.pipeline is installed.
    /// </summary>
    internal static class AudioSystemCommands
    {
        private const string Group = "audiosystem";
        private const string SoundHelp = "Sound as Group/Name, such as Player/Hit";

        [CliGroupCommand(Group, "List all sounds as CSV, one per line. Edit it and pass it to audiosystem import to change many sounds at once.", Effect = CommandEffect.Destructive)]
        internal static ExitCode Export(CommandContext cmd,
            [CliArg("search", "Only sounds whose name contains this text")] string search = null,
            [CliArg("output-path", "File to write, replacing it if it exists. Without it the CSV is returned")] string outputPath = null) =>
            Run(cmd, () =>
            {
                if (outputPath == null)
                {
                    cmd.Result.Write(new { csv = SoundTable.Export(search) });
                    return;
                }
                SoundTable.ExportFile(outputPath, search);
                cmd.Result.Write(new { path = outputPath });
            });

        [CliGroupCommand(Group, "Create, update and rename sounds from CSV. Columns: sound,clips,volume,pitch,loop,range,cooldown,limit,id. " +
            "Only sound is required. Clips are asset paths separated by |, pitch is a number or a range such as 0.9-1.1. " +
            "Missing columns stay unchanged; an empty range, cooldown or limit uses the value of the group. Sounds not listed are kept. " +
            "Rows with an id are matched by it, so changing their name renames the sound. Nothing changes if any row is invalid.",
            Effect = CommandEffect.Idempotent)]
        internal static ExitCode Import(CommandContext cmd,
            [CliArg("csv", "CSV text. Give either csv or file")] string csv = null,
            [CliArg("file", "Path of a CSV file")] string file = null,
            [CliArg("dry-run", "Check the table and list the changes without applying them")] bool dryRun = false,
            [CliArg("folder", "Folder for groups that have to be created")] string folder = SoundAutomation.DefaultFolder) =>
            Run(cmd, () =>
            {
                if ((csv == null) == (file == null))
                    throw new ArgumentException("Give either csv or file.");
                if (file != null && !File.Exists(file))
                    throw new ArgumentException($"No file at '{file}'.");

                foreach (SoundTable.Change change in SoundTable.Import(csv ?? File.ReadAllText(file), dryRun, folder))
                    cmd.Result.WriteRecord(change);
            });

        [CliGroupCommand(Group, "List sound groups with the settings they share with their sounds.", Effect = CommandEffect.ReadOnly)]
        internal static ExitCode Groups(CommandContext cmd) =>
            Run(cmd, () =>
            {
                foreach (SoundAutomation.GroupInfo group in SoundAutomation.Groups())
                    cmd.Result.WriteRecord(group);
            });

        [CliGroupCommand(Group, "Change the settings a group shares with its sounds. Creates the group if needed. Omitted settings stay unchanged.", Effect = CommandEffect.Idempotent)]
        internal static ExitCode SetGroup(CommandContext cmd,
            [CliArg("group", "Name of the group", Required = true)] string group,
            [CliArg("volume", "0 to 1, multiplied with the volume of each sound")] float? volume = null,
            [CliArg("range", "Meters at which a sound becomes silent")] float? range = null,
            [CliArg("cooldown", "Seconds before the same sound can start again")] float? cooldown = null,
            [CliArg("limit", "How many of the same sound can play at once, 0 for unlimited")] int? limit = null,
            [CliArg("play-while-paused", "Keep playing while AudioListener.pause is true, for menu sounds")] bool? playWhilePaused = null,
            [CliArg("folder", "Folder for the group asset, if it has to be created")] string folder = SoundAutomation.DefaultFolder) =>
            Run(cmd, () => cmd.Result.Write(SoundAutomation.SetGroup(group, volume, range, cooldown, limit, playWhilePaused, folder)));

        [CliGroupCommand(Group, "Delete a sound. Requires confirm=true; use dry-run to see which files use it.", Effect = CommandEffect.Destructive)]
        internal static ExitCode Delete(CommandContext cmd,
            [CliArg("sound", SoundHelp, Required = true)] string sound,
            [CliArg("confirm", "Delete the sound. Without it the call is refused")] bool confirm = false,
            [CliArg("dry-run", "Show which files use the sound without deleting it")] bool dryRun = false) =>
            Run(cmd, () =>
            {
                List<string> usedBy = SoundAutomation.FindReferences(sound);
                if (!dryRun)
                {
                    if (!confirm)
                        throw new ArgumentException($"{usedBy.Count} file(s) use '{sound}'. Pass confirm=true to delete it, or dry-run=true to list them.");
                    SoundAutomation.Delete(sound);
                }
                cmd.Result.Write(new { sound, deleted = !dryRun, usedBy });
            });

        [CliGroupCommand(Group, "Assign a sound to a field of a component or ScriptableObject. Open scenes are not saved, assets are.", Effect = CommandEffect.Idempotent)]
        internal static ExitCode Assign(CommandContext cmd,
            [CliArg("sound", SoundHelp, Required = true)] string sound,
            [CliArg("object", "GameObject name or hierarchy path, or the path of a prefab or ScriptableObject", Required = true)] string target,
            [CliArg("field", "Serialized field name", Required = true)] string field,
            [CliArg("component", "Component class name. Leave out for a ScriptableObject")] string component = null) =>
            Run(cmd, () =>
            {
                SoundAutomation.Assign(target, component, field, sound);
                cmd.Result.Write(new { sound, assignedTo = component != null ? $"{target}/{component}.{field}" : $"{target}.{field}" });
            });

        [CliGroupCommand(Group, "List the saved scenes, prefabs and assets that use a sound.", Effect = CommandEffect.ReadOnly)]
        internal static ExitCode References(CommandContext cmd,
            [CliArg("sound", SoundHelp, Required = true)] string sound) =>
            Run(cmd, () =>
            {
                foreach (string path in SoundAutomation.FindReferences(sound))
                    cmd.Result.WriteRecord(new { path });
            });

        [CliGroupCommand(Group, "Show in play mode what is playing and what happened to recent sounds, including why a sound was not heard.", Effect = CommandEffect.ReadOnly)]
        internal static ExitCode Monitor(CommandContext cmd,
            [CliArg("search", "Only sounds whose name contains this text")] string search = null) =>
            Run(cmd, () =>
            {
                foreach (SoundAutomation.MonitorEntry entry in SoundAutomation.Monitor(search))
                    cmd.Result.WriteRecord(entry);
            });

        [CliGroupCommand(Group, "Play a sound in play mode, without a position.", Effect = CommandEffect.Additive)]
        internal static ExitCode Play(CommandContext cmd,
            [CliArg("sound", SoundHelp, Required = true)] string sound) =>
            Run(cmd, () =>
            {
                SoundAutomation.Play(sound);
                cmd.Result.Write(new { sound });
            });

        private static ExitCode Run(CommandContext cmd, Action action)
        {
            try
            {
                action();
                return ExitCode.Success;
            }
            catch (ArgumentException exception)
            {
                cmd.Log.Error(exception.Message);
                return ExitCode.InvalidUsage;
            }
        }
    }
}
