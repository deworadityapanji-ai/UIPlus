using System;
using HarmonyLib;
using NuclearOption.PhysicalHUD;
using UnityEngine;

namespace UIPlus.Helpers;

// HUDModeManager owns both renderers and all shared legacy visibility flags.
internal static class LegacyHudMode
{
    private static bool _switching, _loggedSwitch;
    internal static bool Switching => _switching;
    private static HudCameraView View => HudViews.Current(SceneSingleton<CameraStateManager>.i);
    private static NativeCockpitHud? Desired => !Plugin.IsActive ? null
        : View == HudCameraView.Cockpit && ShortFinalCompat.Guiding ? NativeCockpitHud.Game3D
        : HudViewPolicy.DesiredMode(HudElementPositions.Style.Value, View, Plugin.FlightHud.Value,
            HudViews.Orbit.Value, HudViews.Cockpit.Value, HudViews.HudView.Value, HudViews.CockpitMode.Value);

    internal static bool Required => Desired == NativeCockpitHud.Flat;
    internal static bool Physical => SceneSingleton<HUDModeManager>.i != null &&
        SceneSingleton<HUDModeManager>.i.IsPhysical3D;

    internal static void Initialize() => HUDModeManager.OnHUDModeChanged += Changed;
    internal static void Dispose() => HUDModeManager.OnHUDModeChanged -= Changed;
    private static void Changed(HUDMode mode)
    {
        _screenCheckAt = mode == HUDMode.Physical3D ? Time.time + 0.5f : -1f;
        if (mode == HUDMode.LegacyCanvas) HudElements.ShowAll();
        NativeWeaponPanel.Sync();
    }

    // The 3D HUD's startup box waits, with its placeholder text, for an animation that only plays when the
    // aircraft boots with that HUD on. Switched to later, it would stay on screen for the whole flight.
    private static float _screenCheckAt = -1f;

    private static void HideUnusedStartupScreen()
    {
        if (_screenCheckAt < 0f) return;
        // Still booting: the game plays the animation itself.
        if (!Plugin.IsActive || BootHandler.IsBooting) { _screenCheckAt = -1f; return; }
        if (Time.time < _screenCheckAt) return;
        _screenCheckAt = -1f;
        PhysicalHUDRoot root = SceneSingleton<PhysicalHUDRoot>.i;
        PhysicalLoadingScreen screen = root != null ? root.LoadingScreen : null;
        if (screen != null && screen.gameObject.activeSelf && !screen.IsPlaying) screen.gameObject.SetActive(false);
    }

    internal static void Tick()
    {
        HideUnusedStartupScreen();
        var manager = SceneSingleton<HUDModeManager>.i;
        if (_switching || manager == null || Desired is not NativeCockpitHud choice) return;
        HUDMode mode = choice == NativeCockpitHud.Game3D ? HUDMode.Physical3D : HUDMode.LegacyCanvas;
        if (manager.CurrentMode == mode) return;
        _switching = true;
        try { manager.SetMode(mode); }
        catch (Exception error)
        {
            // Every HUD part and mod listens to this switch, and it can run while an aircraft is still spawning.
            // Letting an error out there stops the game before it fills the fuel tanks.
            if (!_loggedSwitch) Plugin.Logger.LogError($"Something failed while the HUD switched to {mode}: {error}");
            _loggedSwitch = true;
        }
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
    private static class PrepareSwitch
    {
        private static bool Prefix(HUDModeManager __instance, ref HUDMode newMode)
        {
            // Mission exit can skip both OnUnitDisable and OnDestroy on inactive managers.
            var handlers = AccessTools.Field(typeof(HUDModeManager), "OnHUDModeChanged")?.GetValue(null) as Action<HUDMode>;
            if (handlers != null)
                foreach (Action<HUDMode> handler in handlers.GetInvocationList())
                    if (handler.Target is PhysicalHUDAppManager manager && manager == null)
                        HUDModeManager.OnHUDModeChanged -= handler;

            // Native follows the game: a mode chosen by the game (it has no menu setting for this in 0.35)
            // or another mod becomes the cockpit choice. UI Plus's own switches don't count.
            if (!_switching && Plugin.IsActive && HudElementPositions.Style.Value == HudStyle.Native)
                HudViews.CockpitMode.Value = newMode == HUDMode.Physical3D ? NativeCockpitHud.Game3D : NativeCockpitHud.Flat;

            if (Required && newMode == HUDMode.Physical3D) newMode = HUDMode.LegacyCanvas;
            if (__instance.CurrentMode == newMode) return false;
            HudBootAnimation.Cancel();
            HudPresentation.Clear();
            if (newMode == HUDMode.Physical3D)
            {
                // Undo HUD-view overrides while legacy Behaviour.enabled values can still be restored.
                Patches.ChaseHud.UpdateHudViewOverrides(false);
                HudElements.ShowAll();
            }
            return true;
        }
    }
}
