using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using NuclearOption.Networking;
using NuclearOption.UIStyleSystem;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UIPlus.Helpers;

// Displays the name of the highest-priority unselected target currently inside the center
// target designator diamond's 100 px selection radius (matching CombatHUD.TargetSelect(false)).
// Flat HUD only: the game's 3D cockpit HUD keeps its unit markers elsewhere.
internal static class DiamondHoverLabel
{
    private const float SelectRadius = 100f;
    private const float SelectRadiusSq = SelectRadius * SelectRadius;

    private static readonly FieldInfo MarkersField = AccessTools.Field(typeof(CombatHUD), "markers");
    private static readonly FieldInfo WeaponStationField = AccessTools.Field(typeof(CombatHUD), "currentWeaponStation");

    private static GameObject _labelObject;
    private static TextMeshProUGUI _label;
    private static Transform _labelParent;
    private static Unit _lastUnit;

    internal static void Tick()
    {
        CombatHUD hud = SceneSingleton<CombatHUD>.i;
        if (!Plugin.IsActive || !Plugin.TargetNameLabel.Value || DynamicMap.mapMaximized || BootHandler.IsBooting
            || hud == null || hud.aircraft == null || hud.targetDesignator == null
            || !hud.targetDesignator.enabled || !hud.targetDesignator.gameObject.activeInHierarchy)
        {
            Hide();
            return;
        }

        Unit best = FindFirstPriorityTarget(hud, out Vector3 desigPos);
        if (best == null)
        {
            Hide();
            return;
        }

        EnsureLabel(hud.targetDesignator);
        if (_label == null) return;

        if (_lastUnit != best)
        {
            _lastUnit = best;
            _label.text = FormatTargetName(best);
        }

        float size = Mathf.Clamp(PlayerSettings.overlayTextSize > 0f ? PlayerSettings.overlayTextSize : 14f, 12f, 24f);
        if (!Mathf.Approximately(_label.fontSize, size))
            _label.fontSize = size;

        _label.color = ThemeManager.Active != null ? ThemeManager.Active.ColorTheme.HudUnitSelected : Color.green;

        RectTransform rt = _label.rectTransform;
        rt.position = new Vector3(desigPos.x, desigPos.y - 36f, 0f);
        if (!_labelObject.activeSelf)
            _labelObject.SetActive(true);
    }

    internal static void Dispose()
    {
        if (_labelObject != null) Object.Destroy(_labelObject);
        _labelObject = null;
        _label = null;
        _labelParent = null;
        _lastUnit = null;
    }

    private static void Hide()
    {
        if (_labelObject != null && _labelObject.activeSelf)
            _labelObject.SetActive(false);
        _lastUnit = null;
    }

    private static void EnsureLabel(Image designator)
    {
        Transform parent = designator.transform.parent;
        if (parent == null) return;
        if (_label != null && _labelParent == parent) return;

        Dispose();
        _labelParent = parent;
        _labelObject = new GameObject("UIPlusDiamondHoverLabel", typeof(RectTransform));
        _labelObject.transform.SetParent(parent, false);
        _label = _labelObject.AddComponent<TextMeshProUGUI>();
        _label.alignment = TextAlignmentOptions.Center;
        _label.textWrappingMode = TextWrappingModes.NoWrap;
        _label.raycastTarget = false;
        _label.fontSize = 14f;
        _label.richText = false;

        TMP_FontAsset font = TMP_Settings.defaultFontAsset;
        TextMeshProUGUI existing = parent.GetComponentInChildren<TextMeshProUGUI>(true);
        if (existing != null && existing.font != null) font = existing.font;
        if (font != null) _label.font = font;
        // After the font: setting that puts the font's default material back.
        if (existing != null && existing.fontSharedMaterial != null) _label.fontSharedMaterial = existing.fontSharedMaterial;

        RectTransform rt = _label.rectTransform;
        rt.sizeDelta = new Vector2(360f, 32f);
        _labelObject.SetActive(false);
    }

    private static Unit FindFirstPriorityTarget(CombatHUD hud, out Vector3 desigPos)
    {
        desigPos = hud.targetDesignator.transform.position;
        if (!hud.drawUnitMarkers) return null;

        var markers = MarkersField?.GetValue(hud) as List<HUDUnitMarker>;
        if (markers == null || markers.Count == 0) return null;

        Aircraft aircraft = hud.aircraft;
        TargetListSelector selector = SceneSingleton<TargetListSelector>.i;
        WeaponStation station = WeaponStationField?.GetValue(hud) as WeaponStation;
        FactionHQ hq = aircraft.NetworkHQ;

        Unit bestUnit = null;
        float bestPriority = float.NegativeInfinity;

        for (int i = 0; i < markers.Count; i++)
        {
            HUDUnitMarker marker = markers[i];
            if (marker?.image == null || !marker.image.enabled || marker.selected) continue;
            Unit unit = marker.unit;
            if (unit == null || unit.disabled || unit == aircraft) continue;
            if (selector != null && selector.CheckExclusions(unit)) continue;

            Vector3 pos = marker.image.transform.position;
            float dx = desigPos.x - pos.x;
            float dy = desigPos.y - pos.y;
            float sqDist = dx * dx + dy * dy;
            if (sqDist > SelectRadiusSq) continue;

            // Datalink position only: a unit the faction lost track of gives nothing away here.
            if (hq == null || !hq.TryGetKnownPosition(unit, out GlobalPosition known)) continue;

            float worldDist = FastMath.Distance(aircraft.GlobalPosition(), known);
            float priority = AssessPriority(aircraft, hq, station, unit, worldDist, sqDist);
            if (priority > bestPriority)
            {
                bestPriority = priority;
                bestUnit = unit;
            }
        }

        return bestUnit;
    }

    private static float AssessPriority(Aircraft aircraft, FactionHQ hq, WeaponStation station, Unit unit,
        float worldDist, float sqScreenDist)
    {
        float denom = Mathf.Max(worldDist, 1f) * Mathf.Max(sqScreenDist, 1f);

        if (unit.NetworkHQ == hq || unit.NetworkHQ == null || station == null || unit.definition == null)
            return 0.1f / denom;

        OpportunityThreat ot = station.CalcOpportunityThreat(unit.definition, aircraft);
        return Mathf.Max(ot.opportunity + ot.threat, 0.2f) / denom;
    }

    private static string FormatTargetName(Unit unit)
    {
        string code = unit.definition != null && !string.IsNullOrEmpty(unit.definition.code)
            ? unit.definition.code
            : unit.unitName ?? string.Empty;

        if (unit is Aircraft { pilots: not null } ac && ac.pilots.Length > 0 && ac.pilots[0] != null && ac.Player != null)
        {
            string playerName = ac.Player.GetDisplayName(PlayerNameContext.Other);
            if (!string.IsNullOrEmpty(playerName))
                return string.IsNullOrEmpty(code) ? playerName : $"{playerName} ({code})";
        }

        return code;
    }
}
