using HarmonyLib;
using NuclearOption.PhysicalHUD;
using UnityEngine;

namespace UIPlus.Patches;

/// <summary>
/// Game bug: the 3D HUD's low rotor RPM alarm is a looping sound on the aircraft that only the gauge itself
/// stops. Switching to the flat HUD while it sounds puts the gauge to sleep, and the alarm beeps on after the
/// rotor has recovered. Every other gauge with a looping sound stops it when it is switched off.
/// </summary>
[HarmonyPatch(typeof(PhysicalHUDApp), "OnDisable")]
internal static class RotorAlarmFix
{
    private static readonly AccessTools.FieldRef<PhysicalRPMGauge, AudioSource> Alarm =
        AccessTools.FieldRefAccess<PhysicalRPMGauge, AudioSource>("rpmWarningSource");

    private static void Postfix(PhysicalHUDApp __instance)
    {
        if (__instance is not PhysicalRPMGauge gauge) return;
        AudioSource alarm = Alarm(gauge);
        if (alarm != null) alarm.Stop();
    }
}
