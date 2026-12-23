using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace UIPlus.Helpers;

[HarmonyPatch]
internal static class VrsVisibility
{
    private static bool Prepare()
    {
        if (AccessTools.Field(typeof(VRSWarning), "warningObject")?.FieldType == typeof(GameObject)) return true;
        Plugin.Logger.LogWarning("VRSWarning.warningObject unavailable. Keeping stock VRS behaviour.");
        return false;
    }

    private static IEnumerable<MethodBase> TargetMethods()
    {
        foreach (string name in new[] { "Initialize", "Refresh", "OnDisable" })
            yield return AccessTools.Method(typeof(VRSWarning), name);
    }

    // Keep the stock state machine and sound. Redirect only warningObject.SetActive.
    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase original)
    {
        var field = AccessTools.Field(typeof(VRSWarning), "warningObject");
        var toggle = AccessTools.Method(typeof(GameObject), nameof(GameObject.SetActive));
        var display = AccessTools.Method(typeof(VrsVisibility), nameof(Display));
        var code = new List<CodeInstruction>(instructions);
        for (int i = 0; i < code.Count; i++)
        {
            if (i >= 2 && code[i - 2].LoadsField(field) && code[i].Calls(toggle))
            {
                yield return new CodeInstruction(OpCodes.Ldarg_0);
                yield return new CodeInstruction(original.Name == "Initialize" ? OpCodes.Ldc_I4_1 : OpCodes.Ldc_I4_0);
                yield return new CodeInstruction(OpCodes.Call, display);
            }
            else yield return code[i];
        }
    }

    private static void Display(GameObject target, bool visible, VRSWarning app, bool initializing)
    {
        if (target != app.gameObject)
        {
            target.SetActive(visible);
            return;
        }
        var group = target.GetComponent<CanvasGroup>() ?? target.AddComponent<CanvasGroup>();
        group.alpha = visible ? 1f : 0f;
        if (initializing) target.SetActive(true);
    }
}
