#nullable disable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Xml;

namespace UIPlus.Hangar;

[DataContract]
internal sealed class PresetData
{
    [DataMember(Name = "weapons")] public string[] Weapons;
    [DataMember(Name = "fuel")] public float Fuel;
    [DataMember(Name = "liveryKey")] public string LiveryKey;
    [DataMember(Name = "liveryLabel")] public string LiveryLabel;
}

[DataContract]
internal sealed class FavouriteLivery
{
    [DataMember(Name = "key")] public string Key;
    [DataMember(Name = "label")] public string Label;
}

[DataContract]
internal sealed class AircraftPresets
{
    [DataMember(Name = "named")] public Dictionary<string, PresetData> Named;
    [DataMember(Name = "lastUsed", EmitDefaultValue = false)] public PresetData LastUsed;
    [DataMember(Name = "liveries", EmitDefaultValue = false)] public List<FavouriteLivery> Liveries;
}

[DataContract]
internal sealed class PresetFile
{
    [DataMember(Name = "aircraft")] public Dictionary<string, AircraftPresets> Aircraft = new();
    [DataMember(Name = "favourites")] public List<string> Favourites = new();
}

internal static class LoadoutPresets
{
    internal const string LastUsedName = "LAST USED";
    private static class Codec
    {
        internal static readonly DataContractJsonSerializer Json = new(typeof(PresetFile),
            new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true });
    }

    internal static string Key(string stable, string name) => !string.IsNullOrWhiteSpace(stable) ? stable : name ?? "";

    internal static string Name(string raw)
    {
        string name = raw?.Trim() ?? "";
        return name.Length > 0 && name.Length <= 40 && !name.Any(char.IsControl) &&
            !string.Equals(name, LastUsedName, StringComparison.OrdinalIgnoreCase) ? name : "";
    }

    internal static bool Matches(PresetData a, PresetData b) =>
        a != null && b != null && SameWeapons(a.Weapons, b.Weapons) && Math.Abs(a.Fuel - b.Fuel) < 0.001f &&
        ((string.IsNullOrEmpty(a.LiveryKey) && string.IsNullOrEmpty(b.LiveryKey) &&
          string.IsNullOrEmpty(a.LiveryLabel) && string.IsNullOrEmpty(b.LiveryLabel)) ||
         ResolveLivery(a, new[] { b.LiveryKey }, new[] { b.LiveryLabel }) >= 0);

    // Not SequenceEqual: on arrays it can bind to the span version, which on the game's Mono calls
    // Equals on the elements and throws for an empty (null) slot.
    private static bool SameWeapons(string[] a, string[] b)
    {
        int count = a?.Length ?? 0;
        if (count != (b?.Length ?? 0)) return false;
        for (int i = 0; i < count; i++)
            if (!string.Equals(a[i], b[i], StringComparison.Ordinal)) return false;
        return true;
    }

    internal static int Resolve(IReadOnlyList<string> offered, string wanted, int empty)
    {
        if (!string.IsNullOrEmpty(wanted))
            for (int i = 0; i < offered.Count; i++)
                if (string.Equals(offered[i], wanted, StringComparison.Ordinal)) return i;
        return empty;
    }

    internal static int ResolveLivery(PresetData preset, IReadOnlyList<string> keys, IReadOnlyList<string> labels) =>
        ResolveLivery(preset.LiveryKey, preset.LiveryLabel, keys, labels);

    // The offered liveries that are favourites. One missing now (another faction's, or unsubscribed) stays saved.
    internal static HashSet<int> FavouriteLiveries(IReadOnlyList<FavouriteLivery> saved, IReadOnlyList<string> keys,
        IReadOnlyList<string> labels)
    {
        var found = new HashSet<int>();
        if (saved != null)
            foreach (var livery in saved)
            {
                int index = ResolveLivery(livery.Key, livery.Label, keys, labels);
                if (index >= 0) found.Add(index);
            }
        return found;
    }

    internal static void ToggleLivery(AircraftPresets group, int index, IReadOnlyList<string> keys, IReadOnlyList<string> labels)
    {
        group.Liveries ??= new List<FavouriteLivery>();
        if (group.Liveries.RemoveAll(l => ResolveLivery(l.Key, l.Label, keys, labels) == index) == 0)
            group.Liveries.Add(new FavouriteLivery { Key = keys[index], Label = labels[index] });
        if (group.Liveries.Count == 0) group.Liveries = null;
    }

    private static int ResolveLivery(string savedKey, string savedLabel, IReadOnlyList<string> keys, IReadOnlyList<string> labels)
    {
        int key = Resolve(keys, savedKey, -1);
        // Built-in IDs are array indices. Prefer the saved label if a game update reordered them.
        if (key >= 0 && (!savedKey.StartsWith("Builtin:", StringComparison.Ordinal) ||
            string.IsNullOrEmpty(savedLabel) || labels[key] == savedLabel)) return key;
        return Resolve(labels, savedLabel, -1);
    }

    internal static bool Blocked(IReadOnlyList<byte> blockers, IReadOnlyList<string> state)
    {
        if (blockers != null)
            foreach (int index in blockers)
                if (index < state.Count && !string.IsNullOrEmpty(state[index])) return true;
        return false;
    }

    internal static bool CanKeepPairLinked(string left, string right) =>
        string.Equals(left ?? "", right ?? "", StringComparison.Ordinal);

    internal static (int[] Choices, bool[] Missing, bool[] ClearFirst, bool[] SplitPair) Plan(
        IReadOnlyList<string> saved, IReadOnlyList<string>[] offered, int[] empty, string[] current,
        IReadOnlyList<byte>[] blockers, bool[] followsPrevious)
    {
        int count = offered.Length;
        var choices = new int[count];
        var missing = new bool[count];
        var clear = new bool[count];
        var split = new bool[count];
        var target = new string[count];
        for (int i = 0; i < count; i++)
        {
            string wanted = i < saved.Count ? saved[i] : null;
            choices[i] = Resolve(offered[i], wanted, empty[i]);
            missing[i] = !string.IsNullOrEmpty(wanted) && choices[i] == empty[i];
            target[i] = choices[i] >= 0 ? offered[i][choices[i]] : null;
        }
        for (int i = 0; i < count; i++)
            if (!string.IsNullOrEmpty(target[i]) && Blocked(blockers[i], target))
            {
                choices[i] = empty[i];
                missing[i] = true;
            }
        for (int i = 0; i < count; i++)
        {
            if (string.IsNullOrEmpty(current[i])) continue;
            clear[i] = choices[i] == empty[i];
            for (int j = 0; j < count && !clear[i]; j++)
                clear[i] = choices[j] != empty[j] && blockers[j] != null && blockers[j].Contains((byte)i);
        }
        for (int i = 0; i + 1 < count; i++)
            split[i] = followsPrevious[i + 1] && (!CanKeepPairLinked(choices[i] == empty[i] ? null : target[i],
                choices[i + 1] == empty[i + 1] ? null : target[i + 1]) || clear[i] != clear[i + 1]);
        return (choices, missing, clear, split);
    }

    internal static bool Read(Stream input, out PresetFile data)
    {
        try
        {
            if (Codec.Json.ReadObject(input) is PresetFile file)
            {
                file.Aircraft ??= new Dictionary<string, AircraftPresets>();
                file.Favourites ??= new List<string>();
                foreach (string key in file.Aircraft.Keys.ToArray())
                {
                    var group = file.Aircraft[key];
                    if (group == null) { file.Aircraft.Remove(key); continue; }
                    group.Named ??= new Dictionary<string, PresetData>();
                    foreach (string name in group.Named.Keys.ToArray())
                        if (Name(name).Length == 0 || !Valid(group.Named[name])) group.Named.Remove(name);
                    if (!Valid(group.LastUsed)) group.LastUsed = null;
                    group.Liveries?.RemoveAll(l => l == null || string.IsNullOrEmpty(l.Key) && string.IsNullOrEmpty(l.Label));
                }
                file.Favourites = file.Favourites.Where(key => !string.IsNullOrEmpty(key)).Distinct().ToList();
                data = file;
                return true;
            }
        }
        catch (Exception error) when (error is SerializationException or XmlException or FormatException or ArgumentException) { }
        data = new PresetFile();
        return false;
    }

    private static bool Valid(PresetData preset) => preset?.Weapons != null && preset.Fuel >= 0f && preset.Fuel <= 1f;
    internal static void Write(Stream output, PresetFile data) => Codec.Json.WriteObject(output, data);
}
