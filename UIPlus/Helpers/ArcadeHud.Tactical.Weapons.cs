using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UIPlus.Helpers;

internal static partial class ArcadeHud
{
    private const float TacticalWeaponsWidth = 384f;
    private const int TacticalStationsPerRow = 4;
    private static TextMeshProUGUI _tacticalAmmo, _tacticalAmmoDetails, _tacticalWeapon, _tacticalReload;
    private static Image _tacticalWeaponIcon;
    private static RectTransform _tacticalReloadTrack, _tacticalReloadFill;
    private static readonly List<TextMeshProUGUI> TacticalStations = new();
    private static readonly List<Countermeasure> TacticalAllCountermeasures = new();
    private static readonly List<(Countermeasure Source, TextMeshProUGUI Value, TextMeshProUGUI Key, TacticalPulse Pulse)> TacticalCms = new();
    private static WeaponStation _tacticalAmmoStation;
    private static readonly TacticalPulse TacticalAmmoPulse = new();

    private static void BuildWeaponListSkin()
    {
        if (ElementLooks.SkinOf(WeaponList) == ElementLooks.TacticalBlockSkin) BuildTacticalWeapons();
        else if (WingmanClusterSkin) BuildWingmanCluster();
        else BuildArcadeList();
    }

    private static void BuildTacticalWeapons()
    {
        TacticalStations.Clear();
        TacticalCms.Clear();
        TacticalAllCountermeasures.Clear();
        _tacticalAmmoStation = null;
        _list = Rect("Weapons", _root.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), ListBase,
            new Vector2(TacticalWeaponsWidth, 199f));
        const float selectedWidth = 344f, selectedHeight = 72f;
        var selected = TacticalRect("SelectedWeapon", _list, TacticalWeaponsWidth - selectedWidth, -54f, selectedWidth, selectedHeight);
        Frame(selected, TacticalRule, 1f);
        Corners(selected, 9f, TacticalAccent);
        Fill(TacticalRect("SelectedEdge", selected, 0f, 0f, 3f, selectedHeight), TacticalAccent);
        var iconTile = TacticalRect("WeaponIconTile", selected, 8f, -4f, 194f, 64f);
        Fill(iconTile, TacticalPanel);
        var centre = new Vector2(0.5f, 0.5f);
        _tacticalWeaponIcon = Picture(Rect("WeaponIcon", iconTile, centre, centre, Vector2.zero, new Vector2(188f, 64f)), null);
        _tacticalWeaponIcon.preserveAspect = true;
        _tacticalWeapon = TacticalLabel("WeaponName", selected, 15f, 210f, -6f, 128f, 22f);
        _tacticalWeapon.enableAutoSizing = true;
        _tacticalWeapon.fontSizeMin = 11f;
        _tacticalWeapon.fontSizeMax = 15f;
        _tacticalAmmo = TacticalLabel("Ammunition", selected, 32f, 210f, -28f, 78f, 36f, alignment: TextAlignmentOptions.Right);
        _tacticalAmmo.enableAutoSizing = true;
        _tacticalAmmo.fontSizeMin = 22f;
        _tacticalAmmo.fontSizeMax = 32f;
        _tacticalAmmoDetails = TacticalLabel("CapacityAndReserve", selected, 10f, 292f, -28f, 46f, 36f);
        _tacticalAmmoDetails.enableAutoSizing = true;
        _tacticalAmmoDetails.fontSizeMin = 8f;
        _tacticalAmmoDetails.fontSizeMax = 10f;
        _tacticalReloadTrack = TacticalRect("ReloadTrack", _list, 0f, -130f, TacticalWeaponsWidth, 3f);
        Fill(_tacticalReloadTrack, TacticalPanel);
        _tacticalReloadFill = TacticalRect("ReloadFill", _tacticalReloadTrack, 0f, 0f, 0f, 3f);
        Fill(_tacticalReloadFill, TacticalAccent);
        _tacticalReload = TacticalLabel("ReloadStatus", _tacticalReloadTrack, 11f, 0f, -4f, TacticalWeaponsWidth, 14f);
        _tacticalReload.color = TacticalAccent;
        _tacticalReloadTrack.gameObject.SetActive(false);
        if (_builtCapacitorBar) _weaponCap = BuildCapacitorBar(_list, TacticalTopLeft, new Vector2(0f, -149f), TacticalWeaponsWidth, 15f, 11f);
        BuildTacticalCountermeasures();
    }

    private static void BuildTacticalCountermeasures()
    {
        _aircraft.GetComponentsInChildren(true, TacticalAllCountermeasures);
        foreach (var cm in TacticalAllCountermeasures)
        {
            if (cm == null || TacticalCms.Exists(tile => tile.Source.displayName == cm.displayName)) continue;
            TacticalCms.Add((cm, null, null, null));
        }
        float width = Mathf.Min(114f, (TacticalWeaponsWidth - 12f) / Mathf.Max(1, TacticalCms.Count));
        for (int i = 0; i < TacticalCms.Count; i++)
        {
            Countermeasure cm = TacticalCms[i].Source;
            float x = TacticalWeaponsWidth - (TacticalCms.Count - i) * (width + 4f);
            var tile = TacticalRect("Countermeasure", _list, x, 0f, width, 37f);
            Fill(tile, TacticalPanel);
            Fill(TacticalRect("Rule", tile, 0f, 0f, width, 1f), TacticalRule);
            Image icon = Picture(TacticalRect("Icon", tile, 5f, -10f, 23f, 22f), Cutout(cm.displayImage));
            icon.preserveAspect = true;
            icon.enabled = icon.sprite != null;
            TacticalLabel("Type", tile, 10f, 33f, -2f, width - 36f, 13f, ShortCmName(cm.displayName));
            var value = TacticalLabel("Count", tile, 21f, 33f, -14f, width - 62f, 22f);
            value.enableAutoSizing = true;
            value.fontSizeMin = 12f;
            value.fontSizeMax = 21f;
            var chip = TacticalRect("KeyChip", tile, width - 26f, -17f, 22f, 18f);
            Frame(chip, TacticalRule, 1f);
            var key = TacticalLabel("Key", chip, 11f, 1f, 0f, 20f, 18f, alignment: TextAlignmentOptions.Center);
            key.richText = false;
            key.enableAutoSizing = true;
            key.fontSizeMin = 7f;
            key.fontSizeMax = 11f;
            chip.gameObject.SetActive(false);
            TacticalCms[i] = (cm, value, key, new TacticalPulse());
        }
    }

    private static Rect TacticalIconBounds(Color32[] pixels, int width, int height)
    {
        // Find the visible outline, then keep a texel of padding for its antialiased edge.
        int left = width, right = -1, bottom = height, top = -1;
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                if (pixels[y * width + x].a < 12) continue;
                left = Mathf.Min(left, x);
                right = Mathf.Max(right, x);
                bottom = Mathf.Min(bottom, y);
                top = Mathf.Max(top, y);
            }
        }
        if (right < left) return new Rect(0f, 0f, width, height);
        return UnityEngine.Rect.MinMaxRect(Mathf.Max(0, left - 1), Mathf.Max(0, bottom - 1),
            Mathf.Min(width, right + 2), Mathf.Min(height, top + 2));
    }

    private static void RefreshTacticalBindings()
    {
        string key = TacticalKey("Countermeasures");
        foreach (var cm in TacticalCms)
        {
            cm.Key.text = key;
            cm.Key.transform.parent.gameObject.SetActive(key.Length > 0);
        }
    }

    private static void RefreshTacticalWeapons(Aircraft aircraft, List<WeaponStation> stations, WeaponStation current)
    {
        float now = Time.unscaledTime;
        int index = current != null && stations != null ? stations.IndexOf(current) : -1;
        int reserve = index < 0 ? 0 : ReloadsCompat.Reserve(index);
        int loaded = current?.GetAmmoLoaded() ?? 0;
        int capacity = current == null ? 0 : Mathf.Max(current.FullAmmo, current.Ammo);
        _tacticalWeapon.text = current == null ? "NO WEAPON" : ShortName(current);
        _tacticalAmmo.text = current == null ? "--" : loaded.ToString();
        _tacticalAmmoDetails.text = current == null ? "" : $"/ {capacity}" + (reserve > 0 ? $"\n+{reserve} RES" : "");
        if (current != _tacticalAmmoStation)
        {
            TacticalAmmoPulse.Reset();
            _tacticalAmmoStation = current;
        }
        TacticalAmmoPulse.Observe(loaded, now);
        _tacticalAmmo.color = current != null && loaded <= Mathf.Max(1, Mathf.FloorToInt(capacity * 0.15f))
            ? Color.Lerp(TacticalDanger, new Color(1f, 0.67f, 0.58f), TacticalAmmoPulse.Strength(now))
            : Color.Lerp(Color.white, TacticalAccent, TacticalAmmoPulse.Strength(now));
        Sprite sourceIcon = current?.WeaponInfo?.weaponIcon;
        _tacticalWeaponIcon.sprite = Cutout(sourceIcon, trim: true) ?? sourceIcon;
        _tacticalWeaponIcon.enabled = _tacticalWeaponIcon.sprite != null;
        float progress = index < 0 ? -1f : ReloadsCompat.Progress(index);
        _tacticalReloadTrack.gameObject.SetActive(progress >= 0f);
        if (progress >= 0f)
        {
            _tacticalReloadFill.sizeDelta = new Vector2(TacticalWeaponsWidth * Mathf.Clamp01(progress), 3f);
            _tacticalReload.text = $"RELOADING  {progress:P0}";
        }
        ShowCapacitor(_weaponCap);
        if (!_tactical && !_builtCapacitorBar && _capListText.Length > 0)
            _tacticalAmmoDetails.text += "\n" + _capListText;
        RefreshTacticalStations(stations, current);

        var active = aircraft.countermeasureManager?.GetActiveCountermeasure();
        foreach (var tile in TacticalCms)
        {
            var cm = tile.Source;
            bool available = cm != null;
            tile.Value.transform.parent.gameObject.SetActive(available);
            if (!available) continue;
            int ammo = 0;
            foreach (var component in TacticalAllCountermeasures)
                if (component != null && component.displayName == cm.displayName) ammo += component.ammo;
            float charge = cm.chargeable ? aircraft.GetPowerSupply()?.GetCharge() ?? 0f : 0f;
            tile.Value.text = cm.chargeable ? $"{charge:P0}" : ammo.ToString();
            tile.Pulse.Observe(cm.chargeable ? Mathf.Round(charge * 100f) : ammo, now);
            Color side = active != null && active.displayName == cm.displayName ? TacticalAccent : Color.white;
            tile.Value.color = !cm.chargeable && ammo <= 1
                ? Color.Lerp(TacticalDanger, new Color(1f, 0.67f, 0.58f), tile.Pulse.Strength(now))
                : Color.Lerp(side, side == TacticalAccent ? Color.white : TacticalAccent, tile.Pulse.Strength(now));
        }
    }

    private static void RefreshTacticalStations(List<WeaponStation> stations, WeaponStation current)
    {
        int count = stations?.Count ?? 0;
        int columns = Mathf.Min(TacticalStationsPerRow, Mathf.Max(1, count));
        int rows = count == 0 ? 0 : (count + columns - 1) / columns;
        _list.sizeDelta = new Vector2(TacticalWeaponsWidth, 169f + rows * 25f);
        float width = TacticalWeaponsWidth / columns;
        while (TacticalStations.Count < count)
        {
            var slot = TacticalRect("Station", _list, 0f, 0f, 1f, 21f);
            Fill(slot, TacticalPanel);
            TacticalStations.Add(TacticalLabel("Name", slot, 12f, 5f, 0f, 1f, 21f));
        }
        for (int i = 0; i < TacticalStations.Count; i++)
        {
            var name = TacticalStations[i];
            var slot = (RectTransform)name.transform.parent;
            slot.gameObject.SetActive(i < count);
            if (i >= count) continue;
            slot.anchoredPosition = new Vector2(i % columns * width, -169f - i / columns * 25f);
            slot.sizeDelta = new Vector2(width - 4f, 21f);
            name.rectTransform.sizeDelta = new Vector2(width - 13f, 21f);
            var station = stations[i];
            name.text = $"{station.Number}  {ShortName(station)}";
            name.color = station == current ? TacticalAccent : Color.white;
        }
    }
}
