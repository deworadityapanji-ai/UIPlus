using System;
using HarmonyLib;
using NuclearOption.PhysicalHUD;

namespace UIPlus.Helpers;

// HUDModeManager owns both renderers and all shared legacy visibility flags.
internal static class LegacyHudMode
{
    private static bool _loggedOverride, _switching;
    internal static bool Switching => _switching;
    internal static bool Required => Plugin.IsActive &&
        (HudElementPositions.Style?.Value != HudStyle.Native || Plugin.FlightHud?.Value == true ||
         HudViews.Orbit?.Value == true || HudViews.HudView?.Value == true || HudLayoutEditor.IsOpen || HudHide.Hidden ||
         Plugin.LeftInstruments?.Value != HudAttachment.Aircraft ||
         Plugin.RightInstruments?.Value != HudAttachment.Aircraft ||
         Plugin.Compass?.Value != HudAttachment.Aircraft || Plugin.Waterline?.Value != HudAttachment.Aircraft);

    internal static bool Physical => SceneSingleton<HUDModeManager>.i != null &&
        SceneSingleton<HUDModeManager>.i.IsPhysical3D;

    internal static void Initialize() => HUDModeManager.OnHUDModeChanged += Changed;
    internal static void Dispose() => HUDModeManager.OnHUDModeChanged -= Changed;
    private static void Changed(HUDMode mode)
    {
        Tick();
        if (!Physical) HudElements.ShowAll();
    }

    internal static void Tick()
    {
        var manager = SceneSingleton<HUDModeManager>.i;
        if (!Required || manager == null || manager.CurrentMode == HUDMode.LegacyCanvas) return;
        _switching = true;
        try { manager.SetMode(HUDMode.LegacyCanvas); }
        finally { _switching = false; }
    }

    [HarmonyPatch(typeof(PhysicalHUDAppManager), "OnUnitDisable")]
    private static class PhysicalWeaponIndicatorCleanup
    {
        private static Action<PhysicalWeaponIndicator> _unsubscribe;
        private static bool _loggedFailure;

        private static void Prefix(PhysicalHUDAppManager __instance)
        {
            try
            {
                if (__instance == null || __instance.Apps == null) return;

                // Unity skips OnDestroy for apps that have never been active.
                foreach (var app in __instance.Apps)
                {
                    if (app is PhysicalWeaponIndicator indicator && indicator != null)
                    {
                        _unsubscribe ??= AccessTools.MethodDelegate<Action<PhysicalWeaponIndicator>>(
                            AccessTools.Method(typeof(PhysicalWeaponIndicator), "Unsubscribe"));
                        _unsubscribe(indicator);
                    }
                }
            }
            catch (Exception error)
            {
                if (_loggedFailure) return;
                _loggedFailure = true;
                Plugin.Logger?.LogWarning($"Physical HUD weapon indicator cleanup failed: {error.Message}");
            }
        }
    }

    // SetMode announces "HUD Mode: ..." in the chat; UI Plus's own switch stays silent.
    [HarmonyPatch(typeof(GameplayUI), nameof(GameplayUI.GameMessage), typeof(string))]
    private static class QuietSwitch
    {
        private static bool Prefix() => !_switching;
    }

    [HarmonyPatch(typeof(HUDModeManager), nameof(HUDModeManager.SetMode))]
    private static class PreferLegacy
    {
        private static bool Prefix(HUDModeManager __instance, ref HUDMode newMode)
        {
            if (!Required || newMode != HUDMode.Physical3D) return true;
            newMode = HUDMode.LegacyCanvas;
            if (!_loggedOverride)
            {
                _loggedOverride = true;
                Plugin.Logger.LogInfo("UI Plus requires the legacy HUD; keeping LegacyCanvas while its HUD features are enabled.");
            }
            return __instance.CurrentMode != HUDMode.LegacyCanvas;
        }
    }
}
