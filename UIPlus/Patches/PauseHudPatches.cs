using System;
using System.Reflection;
using HarmonyLib;
using NuclearOption.UI;
using TMPro;
using UIPlus.Helpers;

namespace UIPlus.Patches;

internal static class PauseHudPatches
{
    private static FieldInfo _labelField;
    private static TMP_Text _overriddenLabel;
    private static string _vanillaText;

    internal static void Install(Harmony harmony)
    {
        var click = AccessTools.DeclaredMethod(typeof(LeaderboardMenu), "OnHideHUDClicked", Type.EmptyTypes);
        var open = AccessTools.DeclaredMethod(typeof(LeaderboardMenu), nameof(LeaderboardMenu.Open), new[] { typeof(MenuMode) });
        var label = AccessTools.DeclaredField(typeof(LeaderboardMenu), "hideHUDButtonLabel");
        if (click == null || open == null || label == null || !typeof(TMP_Text).IsAssignableFrom(label.FieldType))
        {
            Plugin.Logger.LogWarning("UI Plus could not find the pause menu HUD controls on this game version.");
            return;
        }

        _labelField = label;
        harmony.Patch(click, prefix: new HarmonyMethod(typeof(PauseHudPatches), nameof(BeforeHideHudClicked)));
        harmony.Patch(open, postfix: new HarmonyMethod(typeof(PauseHudPatches), nameof(AfterOpen)));
    }

    private static bool BeforeHideHudClicked(LeaderboardMenu __instance)
    {
        if (!LegacyHudMode.Required)
        {
            RefreshLabel(__instance);
            return true;
        }
        HudHide.Toggle();
        return false;
    }

    private static void AfterOpen(LeaderboardMenu __instance) => RefreshLabel(__instance);

    internal static void RefreshLabel() => RefreshLabel(SceneSingleton<LeaderboardMenu>.i);

    private static void RefreshLabel(LeaderboardMenu menu)
    {
        if (_labelField == null || menu == null) return;
        if (!LegacyHudMode.Required)
        {
            if (_overriddenLabel != null) _overriddenLabel.text = _vanillaText;
            _overriddenLabel = null;
            return;
        }

        if (_labelField.GetValue(menu) is not TMP_Text label || label == null) return;
        if (_overriddenLabel != label)
        {
            _overriddenLabel = label;
            _vanillaText = label.text;
        }
        label.text = HudHide.Hidden ? "SHOW HUD" : "HIDE HUD";
    }
}
