using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UIPlus.Hangar;

// Resolve identities against the live stock controls before applying anything.
internal sealed class StockLoadout
{
    private static readonly FieldInfo FuelField = AccessTools.Field(typeof(LoadoutSelector), "fuelLevel");
    private static readonly FieldInfo LiveryField = AccessTools.Field(typeof(LoadoutSelector), "liveryDropdown");
    private static readonly FieldInfo LiveriesField = AccessTools.Field(typeof(LoadoutSelector), "liveryOptions");
    private static readonly FieldInfo SelectorsField = AccessTools.Field(typeof(LoadoutSelector), "weaponSelectors");
    private static readonly FieldInfo AircraftField = AccessTools.Field(typeof(LoadoutSelector), "aircraft");
    private static readonly FieldInfo BarField = AccessTools.Field(typeof(LoadoutSelector), "backgroundTransform");
    private static readonly FieldInfo OptionsField = AccessTools.Field(typeof(WeaponSelector), "dropdownOptions");
    private static readonly FieldInfo DropdownField = AccessTools.Field(typeof(WeaponSelector), "dropdown");
    private static readonly FieldInfo SetField = AccessTools.Field(typeof(WeaponSelector), "hardpointSet");
    private static readonly FieldInfo PreviewField = AccessTools.Field(typeof(WeaponSelector), "aircraft");

    private readonly LoadoutSelector _selector;
    internal Aircraft Preview => AircraftField?.GetValue(_selector) as Aircraft;
    internal string AircraftKey => Preview is Aircraft aircraft && aircraft != null && aircraft.definition != null
        ? LoadoutPresets.Key(aircraft.definition.jsonKey, aircraft.definition.unitName) : "";
    internal TMP_Dropdown Livery => LiveryField?.GetValue(_selector) as TMP_Dropdown;
    internal Slider Fuel => FuelField?.GetValue(_selector) as Slider;
    internal RectTransform Bar => BarField?.GetValue(_selector) as RectTransform;
    internal List<WeaponSelector> Slots => SelectorsField?.GetValue(_selector) as List<WeaponSelector>;
    internal static TMP_Dropdown Dropdown(WeaponSelector selector) => DropdownField?.GetValue(selector) as TMP_Dropdown;
    internal static Aircraft PreviewAircraft(WeaponSelector selector) => PreviewField?.GetValue(selector) as Aircraft;
    internal List<(LiveryKey Key, string Label)> Liveries =>
        LiveriesField?.GetValue(_selector) as List<(LiveryKey, string)>;

    internal StockLoadout(LoadoutSelector selector) => _selector = selector;

    internal static string MountKey(WeaponMount mount) =>
        mount != null ? LoadoutPresets.Key(mount.jsonKey, mount.mountName) : null;

    internal static bool TryOptions(WeaponSelector selector, TMP_Dropdown dropdown, out List<(int Index, WeaponMount Mount)> result)
    {
        result = null;
        if (selector == null || dropdown == null || !(OptionsField?.GetValue(selector) is IList list) ||
            !ReferenceEquals(DropdownField?.GetValue(selector), dropdown) || list.Count != dropdown.options.Count) return false;
        result = new List<(int, WeaponMount)>(list.Count);
        for (int i = 0; i < list.Count; i++)
        {
            if (!(list[i] is ITuple tuple) || tuple.Length != 2) return false;
            // The multi-edit placeholder is not a weapon or a choice of Empty.
            if (Convert.ToInt32(tuple[0], CultureInfo.InvariantCulture) != 0)
                result.Add((i, tuple[1] as WeaponMount));
        }
        return true;
    }

    internal static HashSet<string> StandardWeapons(WeaponSelector selector)
    {
        var result = new HashSet<string>(StringComparer.Ordinal);
        var aircraft = PreviewAircraft(selector);
        var set = SetField?.GetValue(selector) as HardpointSet;
        var sets = aircraft != null && aircraft.weaponManager != null ? aircraft.weaponManager.hardpointSets : null;
        int index = sets != null && set != null ? Array.IndexOf(sets, set) : -1;
        var standards = aircraft != null ? aircraft.definition?.aircraftParameters?.StandardLoadouts : null;
        if (standards == null || index < 0) return result;
        foreach (StandardLoadout standard in standards)
        {
            var weapons = standard?.loadout?.mounts;
            if (standard == null || standard.disabled || weapons == null || index >= weapons.Count) continue;
            string key = MountKey(weapons[index].WeaponMount);
            if (!string.IsNullOrEmpty(key)) result.Add(key);
        }
        return result;
    }

    private static string LiveryId(LiveryKey key)
    {
        key.Save(out var type, out int index, out string name);
        return type + ":" + (string.IsNullOrEmpty(name) ? index.ToString(CultureInfo.InvariantCulture) : name);
    }

    internal bool TryLiveries(out List<string> keys, out List<string> labels)
    {
        var liveries = Liveries;
        keys = liveries?.ConvertAll(l => LiveryId(l.Key));
        labels = liveries?.ConvertAll(l => l.Label);
        return liveries != null && liveries.Count > 0;
    }

    internal PresetData Capture()
    {
        var slots = Slots;
        Slider fuel = Fuel;
        TMP_Dropdown livery = Livery;
        if (slots == null || fuel == null || livery == null || string.IsNullOrEmpty(AircraftKey)) return null;
        var data = new PresetData { Fuel = fuel.value, Weapons = new string[slots.Count] };
        for (int i = 0; i < slots.Count; i++) data.Weapons[i] = MountKey(slots[i].GetValue());
        var liveries = Liveries;
        if (liveries != null && livery.value >= 0 && livery.value < liveries.Count)
        {
            var (key, label) = liveries[livery.value];
            data.LiveryKey = LiveryId(key);
            data.LiveryLabel = label;
        }
        return data;
    }

    internal List<string> Apply(PresetData preset)
    {
        var selectors = Slots;
        if (selectors == null || Fuel == null || Livery == null)
            return new List<string> { "Loadout controls unavailable" };
        int count = selectors.Count;
        var dropdowns = new TMP_Dropdown[count];
        var sets = new HardpointSet[count];
        var mounts = new WeaponMount[count][];
        var offered = new IReadOnlyList<string>[count];
        var blockers = new IReadOnlyList<byte>[count];
        var followers = new bool[count];
        var empty = new int[count];
        var current = new string[count];
        for (int i = 0; i < count; i++)
        {
            var slot = selectors[i];
            var dropdown = dropdowns[i] = DropdownField?.GetValue(slot) as TMP_Dropdown;
            sets[i] = SetField?.GetValue(slot) as HardpointSet;
            if (!TryOptions(slot, dropdown, out var options) || sets[i] == null)
                return new List<string> { "Stock slot options unavailable" };
            var keys = new string[dropdown.options.Count];
            mounts[i] = new WeaponMount[keys.Length];
            empty[i] = -1;
            foreach (var (index, mount) in options)
            {
                keys[index] = MountKey(mount);
                mounts[i][index] = mount;
                if (mount == null) empty[i] = index;
            }
            if (empty[i] < 0) return new List<string> { "No Empty option for " + SlotName(i) };
            offered[i] = keys;
            blockers[i] = sets[i].precludingHardpointSets;
            followers[i] = i > 0 && sets[i].SymmetryWithPrev;
            current[i] = MountKey(slot.GetValue());
        }

        var plan = LoadoutPresets.Plan(preset.Weapons, offered, empty, current, blockers, followers);
        for (int i = 1; i < count; i++)
            // Stock mirrors via the mount object. Modded options using identical names can
            // still be different objects, so only let stock mirror a genuinely common choice.
            if (followers[i] && mounts[i - 1][plan.Choices[i - 1]] != mounts[i][plan.Choices[i]])
                plan.SplitPair[i - 1] = true;
        for (int i = 0; i < count; i++)
            if (plan.ClearFirst[i]) Set(i, empty[i]);
        for (int i = 0; i < count; i++)
            if (plan.Choices[i] != empty[i])
            {
                if (dropdowns[i].interactable) Set(i, plan.Choices[i]);
                else { plan.Missing[i] = true; Set(i, empty[i]); }
            }

        var skipped = new List<string>();
        for (int i = 0; i < count; i++)
            if (plan.Missing[i] || dropdowns[i].value != plan.Choices[i]) skipped.Add(SlotName(i));
        for (int i = count; i < preset.Weapons.Length; i++)
            if (!string.IsNullOrEmpty(preset.Weapons[i])) skipped.Add(SlotName(i));

        Fuel.value = Mathf.Clamp01(preset.Fuel);
        var liveries = Liveries;
        if (!string.IsNullOrEmpty(preset.LiveryKey) || !string.IsNullOrEmpty(preset.LiveryLabel))
        {
            int choice = liveries != null
                ? LoadoutPresets.ResolveLivery(preset, liveries.ConvertAll(l => LiveryId(l.Key)), liveries.ConvertAll(l => l.Label))
                : -1;
            if (choice >= 0 && choice < Livery.options.Count) Livery.value = choice;
            else skipped.Add("Livery");
        }
        return skipped;

        string SlotName(int slot) => slot < sets.Length && !string.IsNullOrEmpty(sets[slot]?.name)
            ? sets[slot].name : $"Slot {slot + 1}";

        void Set(int slot, int value)
        {
            if (dropdowns[slot].value == value) return;
            // An intermediate stock weapons refresh can re-link a pair if it briefly matches.
            if (followers[slot] && (plan.SplitPair[slot - 1] || !selectors[slot].gameObject.activeSelf))
                selectors[slot - 1].SplitSymmetry();
            if (plan.SplitPair[slot]) selectors[slot].SplitSymmetry();
            dropdowns[slot].value = value;
        }
    }
}
