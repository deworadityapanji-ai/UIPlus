using System;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;

namespace UIPlus.Helpers;

/// <summary>
/// Short Final (landing guidance by RAGessler) draws on the game's 3D HUD only, which UI Plus turns off for its
/// own styles. While it guides the player's aircraft, the cockpit goes to the 3D HUD; the chosen style comes
/// back once guidance is off or the aircraft has landed.
/// </summary>
internal static class ShortFinalCompat
{
    internal const string Guid = "ragessler.shortfinal";
    private const string NeedsHud = " (needs the 3D HUD)";

    internal static bool Working { get; private set; }

    // Short Final's selected runway or pad, null when guidance is off.
    private static Func<object> _target;
    private static Aircraft _aircraft;
    private static bool _flying;
    private static float _liftOff;

    /// <summary>Once, after every mod has loaded.</summary>
    internal static void Initialize(Harmony harmony)
    {
        if (!Chainloader.PluginInfos.TryGetValue(Guid, out var info) || info.Instance == null) return;
        try
        {
            Type selector = info.Instance.GetType().Assembly.GetType("ShortFinal.Selector");
            var target = selector != null ? AccessTools.PropertyGetter(selector, "Current") : null;
            if (target == null)
            {
                Plugin.Logger.LogWarning($"Short Final {info.Metadata.Version} found, but its runway selection changed: the cockpit does not switch to the 3D HUD for it.");
                return;
            }
            _target = (Func<object>)Delegate.CreateDelegate(typeof(Func<object>), target);
            Working = true;
            // Only the wording of a message, so nothing is lost without it.
            var say = AccessTools.Method(selector, "Say", new[] { typeof(string) });
            if (say != null) harmony.Patch(say, prefix: new HarmonyMethod(typeof(ShortFinalCompat), nameof(Reword)));
            Plugin.Logger.LogInfo($"Short Final {info.Metadata.Version}: the cockpit switches to the game's 3D HUD while it guides a landing.");
        }
        catch (Exception e) { Plugin.Logger.LogWarning($"Could not link to Short Final: {e.Message}"); }
    }

    /// <summary>Short Final has a landing display to show, if the cockpit has the 3D HUD.</summary>
    internal static bool Guiding
    {
        get
        {
            if (!Working || !Integrations.ShortFinal.On) return false;
            object target;
            try { target = _target(); }
            catch (Exception e)
            {
                Working = false;
                Plugin.Logger.LogWarning($"Lost the link to Short Final: {e.Message}");
                return false;
            }
            CombatHUD hud = SceneSingleton<CombatHUD>.i;
            Aircraft aircraft = hud != null ? hud.aircraft : null;
            return InFlight(aircraft, target != null) && target != null && !aircraft.disabled;
        }
    }

    // It shows nothing on the ground or during take-off, so the chosen style stays until about when it starts.
    // After touchdown it drops the runway itself, once the aircraft has slowed down.
    private static bool InFlight(Aircraft aircraft, bool selected)
    {
        if (aircraft == null)
        {
            _aircraft = null;
            return false;
        }
        if (aircraft != _aircraft)
        {
            _aircraft = aircraft;
            _flying = false;
            _liftOff = -1f;
        }
        float height = aircraft.radarAlt;
        if (height < 1f)
        {
            _liftOff = -1f;
            if (!selected) _flying = false;
        }
        else if (_liftOff < 0f) _liftOff = Time.time;
        if (!_flying)
            _flying = height > 150f || (height > 30f && !aircraft.gearDeployed) || (_liftOff >= 0f && Time.time - _liftOff > 20f);
        return _flying;
    }

    private static void Reword(ref string __0)
    {
        if (__0 == null || !Integrations.ShortFinal.On || !Plugin.IsActive) return;
        bool cockpit = HudViews.Current(SceneSingleton<CameraStateManager>.i) == HudCameraView.Cockpit;
        __0 = __0.Replace(NeedsHud, cockpit ? "" : " (shown in the cockpit)");
    }
}
