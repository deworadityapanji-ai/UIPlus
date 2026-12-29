using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace UIPlus.Voices;

/// <summary>One line of a voice pack, for subtitles.</summary>
internal sealed class VoiceLine
{
    internal string Speaker = "", Text;
    internal float Seconds;

    private static readonly Regex Duration = new(@"\[(\d+):(\d+)\]\s*$");

    /// <summary>
    /// Reads "fox2_1.wav, Galaxy: Fox Two, good separation. [00:03]" (file, speaker, text, length; speaker
    /// and length may be left out). False for a line that is something else, or that only describes a noise:
    /// "jump_1.wav, Prez: [SFX: woodblock] [00:04]".
    /// </summary>
    internal static bool TryParse(string raw, out string file, out VoiceLine line)
    {
        file = null;
        line = null;
        int comma = raw.IndexOf(',');
        if (comma <= 0) return false;
        file = raw.Substring(0, comma).Trim();
        string rest = raw.Substring(comma + 1).Trim();
        if (file.Length == 0 || rest.Length == 0) return false;
        line = new VoiceLine();
        Match m = Duration.Match(rest);
        if (m.Success)
        {
            line.Seconds = int.Parse(m.Groups[1].Value) * 60 + int.Parse(m.Groups[2].Value);
            rest = rest.Substring(0, m.Index).Trim();
        }
        int colon = rest.IndexOf(": ", StringComparison.Ordinal);
        if (colon > 0 && colon < 40)
        {
            line.Speaker = rest.Substring(0, colon).Trim();
            rest = rest.Substring(colon + 2).Trim();
        }
        line.Text = rest;
        if (rest.StartsWith("[", StringComparison.Ordinal) && rest.IndexOf(']') == rest.Length - 1) return false;
        if (line.Seconds <= 0f) line.Seconds = Math.Max(2f, Math.Min(6f, 1.5f + rest.Length * 0.05f));
        return true;
    }
}

/// <summary>
/// The voice packs on this PC. A pack is a folder of sound files named after what they are for. UI Plus's
/// own folder is in the config folder, where mod updates leave it alone; packs already installed for WSO
/// Yappinator are used where they are.
/// </summary>
internal static class VoicePacks
{
    internal const string RelativeDirectory = "BepInEx/config/UIPlus/VoicePacks";
    private const string DialogueResources = "UIPlus.dialogue.";

    internal static string PlayerDirectory(string configPath) => Path.Combine(configPath, "UIPlus", "VoicePacks");

    internal static bool IsSound(string path) =>
        Path.GetExtension(path).ToLowerInvariant() is ".wav" or ".ogg" or ".mp3";

    /// <summary>Pack name → folder. The player's own folder wins over a pack of the same name elsewhere.</summary>
    internal static SortedDictionary<string, string> Find(string configPath, string pluginPath)
    {
        var packs = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        Add(packs, PlayerDirectory(configPath), any: true);
        // <mod folder>/audio/<pack>, at most two folders deep as mod managers place them.
        foreach (string mod in Folders(pluginPath))
        {
            Add(packs, Path.Combine(mod, "audio"), any: false);
            foreach (string inner in Folders(mod)) Add(packs, Path.Combine(inner, "audio"), any: false);
        }
        return packs;
    }

    private static void Add(SortedDictionary<string, string> packs, string root, bool any)
    {
        foreach (string folder in Folders(root))
        {
            // Another mod's own sounds are not a voice pack: those always came with this file.
            if (!any && !File.Exists(Path.Combine(folder, "eventPriorities.txt"))) continue;
            string name = Path.GetFileName(folder);
            if (!packs.ContainsKey(name) && Sounds(folder).Any()) packs[name] = folder;
        }
    }

    internal static IEnumerable<string> Sounds(string folder)
    {
        try { return Directory.GetFiles(folder).Where(IsSound).OrderBy(f => f, StringComparer.OrdinalIgnoreCase); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return Array.Empty<string>(); }
    }

    private static string[] Folders(string root)
    {
        try { return Directory.Exists(root) ? Directory.GetDirectories(root) : Array.Empty<string>(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return Array.Empty<string>(); }
    }

    internal static Dictionary<VoiceEvent, int> Priorities(string folder)
    {
        Dictionary<VoiceEvent, int> priorities = VoiceEvents.DefaultPriorities();
        string file = Path.Combine(folder, "eventPriorities.txt");
        if (!File.Exists(file)) return priorities;
        foreach (string raw in File.ReadAllLines(file))
        {
            int equals = raw.IndexOf('=');
            if (equals <= 0 || raw.TrimStart().StartsWith("#")) continue;
            if (VoiceEvents.TryParse(raw.Substring(0, equals).Trim(), out VoiceEvent e)
                && int.TryParse(raw.Substring(equals + 1).Trim(), out int priority)) priorities[e] = priority;
        }
        return priorities;
    }

    /// <summary>
    /// Sound file name → its words, from the pack's "*_dialogue.txt". For packs without one, the texts that
    /// come with UI Plus are used, matched by the pack's name (file names are the same in every pack).
    /// </summary>
    internal static Dictionary<string, VoiceLine> Dialogue(string folder)
    {
        var lines = new Dictionary<string, VoiceLine>(StringComparer.OrdinalIgnoreCase);
        foreach (string file in Directory.GetFiles(folder, "*_dialogue.txt")) Read(File.ReadAllLines(file), lines);
        if (lines.Count > 0) return lines;

        string pack = Path.GetFileName(folder);
        var assembly = typeof(VoicePacks).Assembly;
        string known = BestMatch(pack, assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith(DialogueResources, StringComparison.Ordinal))
            .Select(name => name.Substring(DialogueResources.Length).Replace(".txt", "")));
        if (known == null) return lines;
        using var reader = new StreamReader(assembly.GetManifestResourceStream(DialogueResources + known + ".txt"));
        Read(reader.ReadToEnd().Split('\n'), lines);
        return lines;
    }

    /// <summary>
    /// The text that belongs to a pack folder, going by letters and digits only: "skyeye" for "AWACS Sky Eye
    /// (by Littlesneez)". The longest wins, so "Prez _Monarch" gets "prez_monarch" and not "prez".
    /// </summary>
    internal static string BestMatch(string pack, IEnumerable<string> keys)
    {
        string folder = Plain(pack);
        return keys.Where(key => Plain(key).Length > 0 && folder.Contains(Plain(key)))
            .OrderByDescending(key => Plain(key).Length).FirstOrDefault();
    }

    private static string Plain(string name) => new(name.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    private static void Read(IEnumerable<string> raw, Dictionary<string, VoiceLine> lines)
    {
        foreach (string text in raw)
            if (VoiceLine.TryParse(text, out string file, out VoiceLine line)) lines[file] = line;
    }
}
