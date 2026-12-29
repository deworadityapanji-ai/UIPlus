using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace UIPlus.Helpers;

// The game's "Weapons and countermeasures" setting puts them on the HMD (0), in the corner (1) or nowhere (2).
// Its flat HUD can only draw the corner panel, so with HMD chosen it shows nothing. While Native uses the
// flat HUD, HMD counts as corner. The setting itself is never changed and the 3D HUD reads it untouched.
[HarmonyPatch]
internal static class NativeWeaponPanel
{
    private static int _applied = -1;
    private static CombatHUD _appliedTo;

    private static int Effective() => HudViewPolicy.FlatWeapons(PlayerSettings.hudWeapons,
        Plugin.IsActive && HudElementPositions.Style?.Value == HudStyle.Native && !LegacyHudMode.Physical);

    private static IEnumerable<MethodBase> TargetMethods()
    {
        yield return AccessTools.Method(typeof(CombatHUD), nameof(CombatHUD.RefreshSettings));
        foreach (System.Type type in new[] { typeof(WeaponIndicator), typeof(CountermeasureIndicator) })
        {
            yield return AccessTools.Method(type, nameof(HUDApp.RefreshSettings));
            yield return AccessTools.Method(type, nameof(HUDApp.Refresh));
        }
    }

    // Never look the setting up by name: patchers that keep 0.34 mods running put its old true/false version back
    // beside the 0.35 number, and a lookup that finds two fields throws.
    private static bool LoadsSetting(CodeInstruction code) => code.opcode == OpCodes.Ldsfld && code.operand is FieldInfo field &&
        field.DeclaringType == typeof(PlayerSettings) && field.Name == nameof(PlayerSettings.hudWeapons) && field.FieldType == typeof(int);

    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        MethodInfo effective = AccessTools.Method(typeof(NativeWeaponPanel), nameof(Effective));
        foreach (CodeInstruction code in instructions)
        {
            if (LoadsSetting(code)) { code.opcode = OpCodes.Call; code.operand = effective; }
            yield return code;
        }
    }

    // The game reads the setting only when its options are applied, so refresh it when the answer changes.
    internal static void Sync()
    {
        CombatHUD hud = SceneSingleton<CombatHUD>.i;
        if (hud == null) return;
        int now = Effective();
        if (now == _applied && hud == _appliedTo) return;
        _applied = now;
        _appliedTo = hud;
        hud.RefreshSettings();
        foreach (WeaponIndicator app in Object.FindObjectsByType<WeaponIndicator>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            app.RefreshSettings();
        foreach (CountermeasureIndicator app in Object.FindObjectsByType<CountermeasureIndicator>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            app.RefreshSettings();
    }
}
