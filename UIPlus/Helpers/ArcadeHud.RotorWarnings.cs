using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace UIPlus.Helpers;

/// <summary>
/// The helicopter warnings of the game, REDUCE COLLECTIVE (rotor too slow) and VORTEX RING STATE. The game pins
/// them to a point far ahead of the nose, so in third person they hang in the air or leave the screen. The styles
/// with their own HUD show them under PULL UP instead. The game's copies keep running for their state and sound.
/// </summary>
internal static partial class ArcadeHud
{
    private const float RotorWarningStep = 34f;

    private static Tag _collective, _vortex;
    private static readonly List<RPMGauge> RotorGauges = new();
    private static readonly List<VRSWarning> VortexWarnings = new();
    private static readonly List<Graphic> RotorGraphics = new();   // switched off by UI Plus
    private static readonly AccessTools.FieldRef<RPMGauge, GameObject> CollectiveObject =
        AccessTools.FieldRefAccess<RPMGauge, GameObject>("warningObject");
    private static readonly AccessTools.FieldRef<VRSWarning, bool> InVortex =
        AccessTools.FieldRefAccess<VRSWarning, bool>("inVRS");

    private static void FindRotorWarnings(Transform centre)
    {
        ShowNativeRotorWarnings();
        RotorGauges.Clear();
        VortexWarnings.Clear();
        if (centre == null) return;
        centre.GetComponentsInChildren(true, RotorGauges);
        centre.GetComponentsInChildren(true, VortexWarnings);
    }

    /// <summary>The game's own warning graphics, for whoever has to move them.</summary>
    internal static IEnumerable<Transform> NativeRotorWarnings(Transform centre)
    {
        foreach (RPMGauge gauge in centre.GetComponentsInChildren<RPMGauge>(true))
            if (CollectiveObject(gauge) is { } warning && warning != null) yield return warning.transform;
        foreach (VRSWarning warning in centre.GetComponentsInChildren<VRSWarning>(true))
            yield return warning.transform;
    }

    private static void HideNativeRotorWarnings()
    {
        if (RotorGraphics.Count > 0) return;
        foreach (RPMGauge gauge in RotorGauges)
            if (gauge != null && CollectiveObject(gauge) is { } warning && warning != null) Hide(warning);
        foreach (VRSWarning warning in VortexWarnings)
            if (warning != null) Hide(warning.gameObject);

        static void Hide(GameObject warning)
        {
            foreach (Graphic graphic in warning.GetComponentsInChildren<Graphic>(true))
            {
                if (!graphic.enabled) continue;
                graphic.enabled = false;
                RotorGraphics.Add(graphic);
            }
        }
    }

    private static void ShowNativeRotorWarnings()
    {
        foreach (Graphic graphic in RotorGraphics) if (graphic != null) graphic.enabled = true;
        RotorGraphics.Clear();
    }

    private static void UpdateRotorWarnings(Aircraft aircraft, Color alert, bool flash)
    {
        if (_plus) return;   // keeps the game's own
        HideNativeRotorWarnings();
        // On the ground the rotor is slow at every start; the game's alarm is silent there too.
        bool flying = aircraft.radarAlt > aircraft.definition.spawnOffset.y + 1f;
        bool collective = false, vortex = false;
        foreach (RPMGauge gauge in RotorGauges)
            collective |= flying && gauge != null && gauge.isActiveAndEnabled
                          && CollectiveObject(gauge) is { } warning && warning != null && warning.activeSelf;
        foreach (VRSWarning warning in VortexWarnings)
            vortex |= warning != null && warning.isActiveAndEnabled && InVortex(warning);
        SetWarning(_collective, collective ? "REDUCE COLLECTIVE" : null, alert, flash);
        SetWarning(_vortex, vortex ? "VORTEX RING STATE" : null, alert, flash);
    }

    // Below PULL UP, wherever the player has put that.
    private static void PlaceRotorWarnings()
    {
        if (_pullUp == null || _collective == null || _vortex == null) return;
        Under(_collective.Rect, 1);
        Under(_vortex.Rect, _collective.Rect.gameObject.activeSelf ? 2 : 1);

        static void Under(RectTransform tag, int row)
        {
            RectTransform above = _pullUp.Rect;
            tag.localScale = above.localScale;
            tag.localRotation = above.localRotation;
            tag.anchoredPosition = above.anchoredPosition
                + (Vector2)(above.localRotation * new Vector3(0f, -RotorWarningStep * row * above.localScale.y, 0f));
        }
    }
}
