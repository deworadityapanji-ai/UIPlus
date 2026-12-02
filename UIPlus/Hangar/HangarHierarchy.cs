using System.Runtime.CompilerServices;
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UIPlus.Hangar;

// The menu's stock panels persist for one hangar visit. Hardpoints are rebuilt separately.
internal sealed class HangarHierarchy
{
    private static readonly ConditionalWeakTable<AircraftSelectionMenu, HangarHierarchy> Visits = new();

    internal RectTransform[] Rects { get; }

    private HangarHierarchy(AircraftSelectionMenu menu) => Rects = menu.GetComponentsInChildren<RectTransform>(true);

    internal static HangarHierarchy For(AircraftSelectionMenu menu) =>
        Visits.GetValue(menu, owner => new HangarHierarchy(owner));

    internal RectTransform Named(string name)
    {
        foreach (RectTransform rect in Rects)
            if (rect != null && rect.name == name) return rect;
        return null;
    }

    internal RectTransform BackButton(AircraftSelectionMenu menu)
    {
        RectTransform named = null;
        foreach (RectTransform rect in Rects)
        {
            if (rect == null || !rect.TryGetComponent<Button>(out var button)) continue;
            for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
                if (button.onClick.GetPersistentTarget(i) == menu &&
                    button.onClick.GetPersistentMethodName(i) == nameof(AircraftSelectionMenu.ReturnToMap))
                    return rect;
            if (named != null) continue;
            if (rect.name is "Back" or "BackButton" or "Back Button")
                named = rect;
            else
            {
                string caption = button.GetComponentInChildren<TMP_Text>(true)?.text?.Trim(' ', '<', '‹', '◀', '>');
                if (string.Equals(caption, "Back", StringComparison.OrdinalIgnoreCase)) named = rect;
            }
        }
        return named;
    }
}
