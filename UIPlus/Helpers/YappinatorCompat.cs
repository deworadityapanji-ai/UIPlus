using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using Mono.Cecil;
using UIPlus.Voices;
using UnityEngine;

namespace UIPlus.Helpers;

/// <summary>
/// A separately installed WSO Yappinator. Copies up to 2.1.6 (nikkorap's own and Neutral Observer's) use
/// parts of the game that are gone and stay silent, so the built-in voices take over and the player is
/// asked to delete that copy. A newer one made by someone else is left to do the talking: UI Plus only
/// watches its playback, to show each line as a subtitle.
/// </summary>
internal static class YappinatorCompat
{
    internal enum Copy { None, Broken, Working }

    internal const string Guid = "com.nikkorap.WSOYappinator";
    private static readonly Version LastBroken = new(2, 1, 6);

    internal static Copy Installed { get; private set; }
    internal static bool Working { get; private set; }
    internal static string Description { get; private set; } = "";

    // By file name: Yappinator names its clips from their path.
    private static readonly Dictionary<string, VoiceLine> Lines = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Once, after every mod has loaded.</summary>
    internal static void Initialize()
    {
        PluginInfo info = Find();
        if (info == null) return;
        Version version = info.Metadata.Version;
        string file = Path.GetFileName(info.Location);
        Description = $"{info.Metadata.Name} {version} ({file})";
        string missing = MissingFromGame(info.Location);
        bool old = new Version(version.Major, version.Minor, Math.Max(0, version.Build)) <= LastBroken;
        Installed = old || missing != null || info.Instance == null ? Copy.Broken : Copy.Working;
        if (Installed == Copy.Broken)
        {
            Plugin.Logger.LogWarning($"{Description} does not work on this version of the game{(missing != null ? $" (it needs {missing}, which is gone)" : "")}. "
                + $"UI Plus has it built in, so please delete {info.Location}. Voice packs next to it keep working.");
            Silence(info);
            return;
        }
        Connect(info);
    }

    // The forks share nikkorap's id so far; one with an id of its own is known by its code.
    private static PluginInfo Find() =>
        Chainloader.PluginInfos.TryGetValue(Guid, out PluginInfo info) ? info
        : Chainloader.PluginInfos.Values.FirstOrDefault(p => p.Metadata.GUID.EndsWith(".WSOYappinator", StringComparison.OrdinalIgnoreCase));

    /// <summary>The first thing in the game a mod's file refers to that this version does not have, or null.</summary>
    private static string MissingFromGame(string location)
    {
        try
        {
            Assembly game = typeof(Aircraft).Assembly;
            using ModuleDefinition module = ModuleDefinition.ReadModule(location);
            foreach (MemberReference member in module.GetMemberReferences())
            {
                TypeReference declaring = member.DeclaringType?.GetElementType();
                if (declaring == null || declaring.Scope.Name != game.GetName().Name) continue;
                Type type = game.GetType(declaring.FullName.Replace('/', '+'));
                if (type == null || !Has(type, member.Name)) return $"{declaring.Name}.{member.Name}";
            }
        }
        catch (Exception e) { Plugin.Logger.LogDebug($"Could not check {location}: {e.Message}"); }
        return null;
    }

    private static bool Has(Type type, string member)
    {
        const BindingFlags all = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        for (; type != null; type = type.BaseType)
            if (type.GetMember(member, all).Length > 0) return true;
        return false;
    }

    // Should part of it still work, it must not talk over the built-in voices.
    private static void Silence(PluginInfo info)
    {
        try
        {
            if (Player(info) is MethodInfo play)
                new Harmony(MyPluginInfo.PLUGIN_GUID + ".yappinator").Patch(play, prefix: new HarmonyMethod(typeof(YappinatorCompat), nameof(Mute)));
        }
        catch (Exception e) { Plugin.Logger.LogDebug($"Could not mute {Description}: {e.Message}"); }
    }

    private static bool Mute() => !CopilotVoices.Active;

    private static MethodInfo Player(PluginInfo info)
    {
        Type player = info.Instance != null ? info.Instance.GetType().Assembly.GetType("WSOYappinator.AudioPlayer") : null;
        return player != null ? AccessTools.Method(player, "TryPlay") : null;
    }

    private static void Connect(PluginInfo info)
    {
        try
        {
            if (Player(info) is not MethodInfo play)
            {
                Plugin.Logger.LogWarning($"{Description} found, but its audio player changed: no voice subtitles.");
                return;
            }
            string audio = Path.Combine(Path.GetDirectoryName(info.Location) ?? "", "audio");
            if (Directory.Exists(audio))
                foreach (string pack in Directory.GetDirectories(audio))
                    foreach (var line in VoicePacks.Dialogue(pack))
                    {
                        // Two packs can use the same file names; the folder is part of the clip's name.
                        Lines[Path.GetFileName(pack) + "/" + line.Key] = line.Value;
                        if (!Lines.ContainsKey(line.Key)) Lines[line.Key] = line.Value;
                    }
            new Harmony(MyPluginInfo.PLUGIN_GUID + ".yappinator").Patch(play, postfix: new HarmonyMethod(typeof(YappinatorCompat), nameof(Played)));
            Working = true;
            Plugin.Logger.LogInfo($"{Description} found: it does the talking, the built-in voices stay off. Its lines show as subtitles.");
        }
        catch (Exception e) { Plugin.Logger.LogWarning($"{Description}: voice subtitles unavailable: {e.Message}"); }
    }

    private static void Played(AudioClip clip)
    {
        try
        {
            if (clip == null || string.IsNullOrEmpty(clip.name) || !Integrations.Yappinator.On) return;
            string file = Path.GetFileName(clip.name), pack = Path.GetFileName(Path.GetDirectoryName(clip.name) ?? "");
            if (Lines.TryGetValue(pack + "/" + file, out VoiceLine line) || Lines.TryGetValue(file, out line))
                ArcadeHud.QueueVoice(line.Speaker, line.Text, line.Seconds);
        }
        catch (Exception e) { Plugin.Logger.LogWarning("Voice subtitle: " + e.Message); }
    }
}
