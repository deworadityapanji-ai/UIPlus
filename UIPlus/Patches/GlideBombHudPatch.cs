using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace UIPlus.Patches;

/// <summary>
/// The game's 3D HUD gives glide bombs the guided-missile display (range ladder, MAX, MIN, SHOOT), but its
/// flat HUD, used outside the cockpit and by every custom style, counts them as neither bomb nor missile and
/// shows nothing. Show the missile display there too.
/// </summary>
[HarmonyPatch(typeof(CombatHUD), nameof(CombatHUD.ShowWeaponStation))]
internal static class GlideBombHudPatch
{
    private static readonly FieldInfo NoDisplay = AccessTools.Field(typeof(CombatHUD), "NoWeaponUI");
    private static readonly FieldInfo MissileDisplay = AccessTools.Field(typeof(CombatHUD), "MissileUI");

    private static void Prefix(CombatHUD __instance, WeaponStation weaponStation, out GameObject __state)
    {
        __state = null;
        WeaponInfo info = weaponStation?.WeaponInfo;
        if (!Plugin.IsActive || info == null || NoDisplay == null || MissileDisplay == null) return;
        // The display asks the weapon's own prefab for its range, so one is needed.
        if (!info.glideBomb || info.bomb || info.weaponPrefab == null || info.weaponPrefab.GetComponent<Missile>() == null) return;
        if (MissileDisplay.GetValue(__instance) is not GameObject missile || missile == null) return;
        __state = NoDisplay.GetValue(__instance) as GameObject;
        if (__state != null) NoDisplay.SetValue(__instance, missile);
    }

    // A finalizer, so the empty display comes back even when something in the game's method fails.
    private static void Finalizer(CombatHUD __instance, GameObject __state)
    {
        if (__state != null) NoDisplay.SetValue(__instance, __state);
    }
}
