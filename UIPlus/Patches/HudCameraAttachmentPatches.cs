using UIPlus.Helpers;
using HarmonyLib;

namespace UIPlus.Patches;

// Restore only before a real native layout refresh. HUDAppManager keeps explicit
// app references, so data refreshes do not need the original parent every frame.
[HarmonyPatch(typeof(HUDAppManager), nameof(HUDAppManager.RefreshSettings))]
internal static class RestoreHudLayoutBeforeSettings
{
    [HarmonyPrefix]
    static void Prefix() => HudElements.RestoreAttachments();

    [HarmonyPostfix, HarmonyPriority(Priority.Last)]
    static void Postfix() => HudPresentation.ReapplyRwr();
}

[HarmonyPatch(typeof(FlightHud), nameof(FlightHud.EnableCanvas))]
internal static class RestoreRwrAfterHudVisibility
{
    [HarmonyPostfix, HarmonyPriority(Priority.Last)]
    static void Postfix() => HudPresentation.ReapplyRwr();
}
