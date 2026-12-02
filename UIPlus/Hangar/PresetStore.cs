using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Threading.Tasks;
using BepInEx;

namespace UIPlus.Hangar;

internal static class PresetStore
{
    private static string FilePath => Path.Combine(Paths.ConfigPath, "UIPlus", "LoadoutPresets.json");
    private static PresetFile _data;
    private static Task<(PresetFile Data, string Warning)> _read;
    private static readonly Queue<Action<PresetFile>> Pending = new();

    internal static void Warm()
    {
        if (_data != null || _read != null) return;
        string path = FilePath;
        _read = Task.Run(() => Read(path));
    }

    internal static bool TryGet(out PresetFile data)
    {
        if (_data == null)
        {
            Warm();
            if (!_read.IsCompleted) { data = null; return false; }
            if (_read.Status == TaskStatus.RanToCompletion)
            {
                var (loaded, warning) = _read.Result;
                _data = loaded;
                if (warning != null) Plugin.Logger.LogWarning(warning);
            }
            else
            {
                _data = new PresetFile();
                Plugin.Logger.LogWarning($"Loadout presets: could not read the file. {_read.Exception?.GetBaseException().Message}");
            }
            _read = null;
        }
        data = _data;
        return true;
    }

    private static (PresetFile Data, string Warning) Read(string path)
    {
        using var timing = new UiTiming("preset file read and JSON decode (worker)", perf: true);
        try
        {
            if (!File.Exists(path)) return (new PresetFile(), null);
            using var input = File.OpenRead(path);
            if (LoadoutPresets.Read(input, out PresetFile data)) return (data, null);
            return (data, "Loadout presets: invalid JSON. Starting with an empty list; the original is kept as .bak on the next save.");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return (new PresetFile(), $"Loadout presets: could not read the file. {error.Message}");
        }
    }

    internal static bool RecordLastUsed(string aircraft, PresetData data)
    {
        Action<PresetFile> save = file => For(file, aircraft).LastUsed = data;
        if (TryGet(out _))
        {
            FlushPending();
            return Edit(save);
        }
        // A rapid FLY can leave the hangar before the reader completes. Retain just the snapshot.
        Pending.Enqueue(save);
        return false;
    }

    internal static void FlushPending()
    {
        if (Pending.Count > 0 && TryGet(out _))
            while (Pending.Count > 0) Edit(Pending.Dequeue());
    }

    internal static bool Edit(Action<PresetFile> edit)
    {
        if (!TryGet(out PresetFile current)) return false;
        string path = FilePath;
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            // Only publish edits in memory after the atomic write succeeds.
            using var copy = new MemoryStream();
            LoadoutPresets.Write(copy, current);
            copy.Position = 0;
            if (!LoadoutPresets.Read(copy, out PresetFile next)) return false;
            edit(next);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                LoadoutPresets.Write(output, next);
                output.Flush(flushToDisk: true);
            }
            if (File.Exists(path)) File.Replace(temp, path, path + ".bak");
            else File.Move(temp, path);
            _data = next;
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or SerializationException)
        {
            Plugin.Logger.LogWarning($"Loadout presets: could not save. {error.Message}");
            return false;
        }
        finally
        {
            try { if (File.Exists(temp)) File.Delete(temp); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        }
    }

    internal static AircraftPresets For(PresetFile file, string aircraft)
    {
        if (!file.Aircraft.TryGetValue(aircraft, out AircraftPresets group))
            file.Aircraft.Add(aircraft, group = new AircraftPresets { Named = new() });
        return group;
    }
}
