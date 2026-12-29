using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using NuclearOption.Networking;
using NuclearOption.PhysicalHUD;

namespace UIPlus.Voices;

// The moments the game has no event for. Each only reports; nothing in the game changes.

[HarmonyPatch(typeof(MountedMissile), nameof(MountedMissile.Fire))]
internal static class VoiceMissileFired
{
    private static readonly Dictionary<WeaponInfo, VoiceEvent> Known = new();

    private static void Postfix(MountedMissile __instance, Unit owner)
    {
        if (CopilotVoices.Active && GameManager.IsLocalAircraft(owner as Aircraft)) CopilotVoices.Trigger(Kind(__instance.info));
    }

    private static VoiceEvent Kind(WeaponInfo info)
    {
        if (info == null) return VoiceEvent.fireMissile;
        if (Known.TryGetValue(info, out VoiceEvent kind)) return kind;
        MissileSeeker seeker = info.weaponPrefab != null ? info.weaponPrefab.GetComponent<MissileSeeker>() : null;
        kind = info.nuclear ? VoiceEvent.fireNuclear
            : info.bomb || info.glideBomb || info.name.IndexOf("glide", StringComparison.OrdinalIgnoreCase) >= 0 ? VoiceEvent.fireBomb
            : info.laserGuided ? VoiceEvent.fireAGR
            : seeker switch
            {
                IRSeeker => VoiceEvent.fireFox2,
                ARMSeeker => VoiceEvent.fireARM,
                ARHSeeker => VoiceEvent.fireFox3,
                OpticalSeekerCruiseMissile => VoiceEvent.fireCruise,
                OpticalSeeker => VoiceEvent.fireAGM,
                _ => VoiceEvent.fireMissile,
            };
        return Known[info] = kind;
    }
}

[HarmonyPatch(typeof(FactionHQ), nameof(FactionHQ.ReportKillAction))]
internal static class VoiceKill
{
    private static void Postfix(Player player, Unit target)
    {
        if (!CopilotVoices.Active || !GameManager.IsLocalPlayer(player)) return;
        CopilotVoices.Trigger(target switch
        {
            GroundVehicle => VoiceEvent.killGround,
            Building => VoiceEvent.killBuilding,
            Aircraft => VoiceEvent.killAircraft,
            Missile => VoiceEvent.killMissile,
            Ship => VoiceEvent.killShip,
            _ => VoiceEvent.killGeneric,
        });
    }
}

[HarmonyPatch(typeof(CombatHUD), nameof(CombatHUD.DisplayHit))]
internal static class VoiceHit
{
    private static void Postfix() { if (CopilotVoices.Active) CopilotVoices.Trigger(VoiceEvent.HitMarker); }
}

[HarmonyPatch(typeof(GLOC), "LOC")]
internal static class VoiceBlackout
{
    private static void Prefix() { if (CopilotVoices.Active) CopilotVoices.Trigger(VoiceEvent.onGLOC); }
}

[HarmonyPatch(typeof(Aircraft), nameof(Aircraft.CheckNeedsFuel))]
internal static class VoiceFuelAndHeight
{
    private static void Postfix(Aircraft __instance, float fuelRatio)
    {
        if (!CopilotVoices.Active || !GameManager.IsLocalAircraft(__instance)) return;
        if (fuelRatio < 0.2f) CopilotVoices.TriggerOccasional(VoiceEvent.fuelLow);
        if (__instance.speed <= 100f) return;
        if (__instance.radarAlt < 5f) CopilotVoices.TriggerOccasional(VoiceEvent.lowflying);
        else if (__instance.radarAlt > 15000f) CopilotVoices.TriggerOccasional(VoiceEvent.highflying);
    }
}

[HarmonyPatch]
internal static class VoiceFlares
{
    // The game keeps this class to itself.
    private static MethodBase TargetMethod() => AccessTools.Method(AccessTools.Inner(typeof(CountermeasureManager), "CountermeasureStation"), "Fire");

    private static void Postfix(Aircraft aircraft, int ___ammo)
    {
        if (CopilotVoices.Active && ___ammo is > 1 and <= 5 && GameManager.IsLocalAircraft(aircraft))
            CopilotVoices.Trigger(VoiceEvent.noFlares, 10f);
    }
}

// The gun cross comes onto the target: one patch per HUD.
[HarmonyPatch(typeof(HUDBoresightState), "DisplayLead")]
internal static class VoiceGuns
{
    private static bool _onTarget;

    private static void Postfix(bool __result, bool lookingAtTarget) => Report(__result && lookingAtTarget);

    internal static void Report(bool onTarget)
    {
        if (onTarget && !_onTarget && CopilotVoices.Active) CopilotVoices.Trigger(VoiceEvent.guns);
        _onTarget = onTarget;
    }
}

[HarmonyPatch(typeof(PhysicalHUDBoresightState), "DisplayLead")]
internal static class VoiceGuns3D
{
    private static void Postfix(bool __result, bool lookingAtTarget) => VoiceGuns.Report(__result && lookingAtTarget);
}
