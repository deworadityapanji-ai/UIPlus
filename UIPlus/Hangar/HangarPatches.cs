using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using NuclearOption.Networking;
using NuclearOption.MissionEditorScripts.Buttons;
using UnityEngine;
using InputPlayer = Rewired.Player;

namespace UIPlus.Hangar;

[HarmonyPatch(typeof(AircraftSelectionMenu), nameof(AircraftSelectionMenu.Initialize))]
internal static class HangarOpenTiming
{
    private static void Prefix(out UiTiming __state) => __state = new UiTiming("aircraft selection initialization (stock and hooks)", perf: true);
    private static void Postfix(ref UiTiming __state) => __state.Dispose();
}

[HarmonyPatch(typeof(AircraftInventoryMenu), nameof(AircraftInventoryMenu.Initialize))]
internal static class HangarInitializePatch
{
    private static void Prefix(AircraftInventoryMenu __instance) => HangarList.BeforeInitialize(__instance);

    // Record the newly created vanilla instances before other postfixes can replace their roster.
    [HarmonyPriority(Priority.First)]
    private static void Postfix(AircraftInventoryMenu __instance, Player __0) => HangarList.StartFor(__instance, __0);
}

[HarmonyPatch]
internal static class HangarRefreshPatch
{
    private static IEnumerable<MethodBase> TargetMethods()
    {
        yield return AccessTools.Method(typeof(AircraftInventoryMenu), nameof(AircraftInventoryMenu.Refresh));
        yield return AccessTools.Method(typeof(AircraftInventoryMenu), "Player_OnReserveNotice");
    }

    [HarmonyPriority(Priority.Last)]
    private static void Postfix(AircraftInventoryMenu __instance) => HangarList.InventoryChanged(__instance);
}

[HarmonyPatch(typeof(AircraftSelectionButton), nameof(AircraftSelectionButton.UpdateOwned))]
internal static class HangarOwnedPatch
{
    private static void Postfix(AircraftSelectionButton __instance) => HangarList.OwnedChanged(__instance);
}

[HarmonyPatch(typeof(AircraftSelectionButton), nameof(AircraftSelectionButton.SetHoverText))]
internal static class HangarHoverPatch
{
    private static readonly FieldInfo StockText = AccessTools.Field(typeof(ShowHoverText), "showText");

    private static void Postfix(AircraftSelectionButton __instance, ShowHoverText ___buttonHoverText)
    {
        string name = HangarList.DisplayName(__instance);
        if (!string.IsNullOrWhiteSpace(name) && ___buttonHoverText != null &&
            StockText?.GetValue(___buttonHoverText) is string text)
            ___buttonHoverText.SetText(name + "\n" + text);
    }
}

[HarmonyPatch]
internal static class HangarTextInputPatch
{
    private static IEnumerable<MethodBase> TargetMethods()
    {
        yield return AccessTools.Method(typeof(AircraftSelectionMenu), "Update");
        yield return AccessTools.Method(typeof(GameplayUI), "Update");
        yield return AccessTools.Method(typeof(CameraControlUI), "Update");
        yield return AccessTools.Method(typeof(CameraSelectionState), "MoveCamera");
        yield return AccessTools.Method(typeof(ExtraUiInput), "Update");
        yield return AccessTools.Method(typeof(MessageUI), "CheckChatBox");
    }

    // Gate only specific hotkeys. Leave Free Look, mouse buttons and timed presses/releases to
    // the game so its camera state, cursor flags and release handling always run.
    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var replacements = new Dictionary<MethodInfo, MethodInfo>();
        Replace(typeof(Input), "GetKeyDown", new[] { typeof(KeyCode) }, nameof(KeyDown));
        Replace(typeof(InputPlayer), "GetButton", new[] { typeof(string) }, nameof(Button));
        Replace(typeof(InputPlayer), "GetButtonDown", new[] { typeof(string) }, nameof(ButtonDown));
        Replace(typeof(InputPlayer), "GetAxis", new[] { typeof(string) }, nameof(ViewAxis));
        foreach (CodeInstruction instruction in instructions)
        {
            if ((instruction.opcode == OpCodes.Call || instruction.opcode == OpCodes.Callvirt) &&
                instruction.operand is MethodInfo call && replacements.TryGetValue(call, out MethodInfo replacement))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = replacement;
            }
            yield return instruction;
        }

        void Replace(System.Type type, string name, System.Type[] parameters, string wrapper)
        {
            MethodInfo original = AccessTools.Method(type, name, parameters);
            if (original != null) replacements.Add(original, AccessTools.Method(typeof(HangarTextInputPatch), wrapper));
        }
    }

    private static bool KeyDown(KeyCode key) =>
        !(key == KeyCode.Escape && HangarList.ConsumesEscape) &&
        !(key == KeyCode.Space && HangarList.Typing) && Input.GetKeyDown(key);

    private static bool Button(InputPlayer player, string action) =>
        !(action == "Pause" && HangarList.ConsumesEscape) && player.GetButton(action);

    private static bool ButtonDown(InputPlayer player, string action) =>
        !(action == "Pause" && HangarList.ConsumesEscape) &&
        !((action == "Map" || action == "Open Chat" || action == "Slow Motion") && HangarList.Typing) &&
        player.GetButtonDown(action);

    private static float ViewAxis(InputPlayer player, string action) =>
        (action == "Pan View" || action == "Tilt View" || action == "Zoom View") && HangarWheel.ConsumesWheel
            ? 0f : player.GetAxis(action);
}
