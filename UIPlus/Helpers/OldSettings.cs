using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using BepInEx.Configuration;

namespace UIPlus.Helpers;

/// <summary>
/// The settings file of a separate mod that is now built in, so the player's choices carry over: each is
/// the starting value of UI Plus's own setting. The file is only read.
/// </summary>
internal sealed class OldSettings
{
    private readonly Dictionary<(string, string), string> _values = new();

    internal OldSettings(string fileName)
    {
        try
        {
            string path = Path.Combine(Paths.ConfigPath, fileName);
            if (!File.Exists(path)) return;
            string section = "";
            foreach (string raw in File.ReadAllLines(path))
            {
                string line = raw.Trim();
                int equals = line.IndexOf('=');
                if (line.StartsWith("#")) continue;
                if (line.StartsWith("[") && line.EndsWith("]")) section = line.Substring(1, line.Length - 2);
                else if (equals > 0) _values[(section, line.Substring(0, equals).Trim())] = line.Substring(equals + 1).Trim();
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Plugin.Logger.LogWarning($"Could not read {fileName}: {e.Message}");
        }
    }

    internal T Get<T>(string section, string key, T fallback)
    {
        if (!_values.TryGetValue((section, key), out string text)) return fallback;
        try { return TomlTypeConverter.ConvertToValue<T>(text); }
        catch (Exception) { return fallback; }
    }
}
