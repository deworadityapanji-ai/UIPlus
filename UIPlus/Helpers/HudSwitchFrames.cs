using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace UIPlus.Helpers;

// Disabled by default. Only an armed eight-frame window formats strings or runs a coroutine.
internal static class HudSwitchFrames
{
    private static ConfigEntry<bool> _enabled;
    private static MonoBehaviour _owner;
    private static Coroutine _endOfFrame;
    private static readonly WaitForEndOfFrame EndOfFrame = new();
    private static readonly Vector3[] Corners = new Vector3[4];
    private static readonly HashSet<Transform> Changed = new();
    private static readonly HashSet<string> Paths = new();
    private static readonly StringBuilder PathText = new();
    private static int _remaining, _frame = -1, _sampleFrame = -1, _callbacks, _switch;
    private static string _previousState, _mapSample, _rwrSample;
    private static bool _reportedFailure;

    internal static bool Enabled => _enabled?.Value == true;
    private static bool Tracing => Enabled && _remaining > 0;

    internal static void Bind(ConfigFile config) => _enabled = config.Bind("Debug", "LogHudSwitchFrames", false,
        "Log map and KaceyTronic RWR geometry for eight rendered frames after each camera switch, at the last canvas callback and end of frame.");

    internal static void Initialize(MonoBehaviour owner)
    {
        _owner = owner;
        // Keep the sampler after the presentation repair and uGUI's normal layout callback.
        Canvas.willRenderCanvases += BeforeRender;
    }

    internal static void Dispose()
    {
        Canvas.willRenderCanvases -= BeforeRender;
        if (_endOfFrame != null && _owner != null) _owner.StopCoroutine(_endOfFrame);
        _endOfFrame = null;
        _owner = null;
        _remaining = 0;
        Changed.Clear();
        Paths.Clear();
    }

    internal static void AfterLayout()
    {
        if (!Tracing) return;
        // Other HUDs register canvas callbacks during their first update. Sample after them.
        Canvas.willRenderCanvases -= BeforeRender;
        Canvas.willRenderCanvases += BeforeRender;
    }

    internal static void BeforeSwitch()
    {
        if (!Enabled) return;
        _previousState = State();
        _remaining = 8;
        _switch++;
        _sampleFrame = -1;
        // The state entry and Minimize hooks run inside SwitchState, before its postfix.
        Path("SwitchState.begin");
    }

    internal static void AfterSwitch()
    {
        if (!Enabled) return;
        Path("SwitchState.end");
        Plugin.Logger.LogInfo($"UI Plus switch-frame: switch={_switch} f={Time.frameCount} {_previousState} -> {State()}");
        if (_owner != null && _endOfFrame == null) _endOfFrame = _owner.StartCoroutine(FinishFrames());
    }

    private static void Frame()
    {
        if (_frame == Time.frameCount) return;
        _frame = Time.frameCount;
        _callbacks = 0;
        Changed.Clear();
        Paths.Clear();
        PathText.Clear();
    }

    internal static void Path(string name)
    {
        if (!Tracing) return;
        Frame();
        if (!Paths.Add(name)) return;
        if (PathText.Length > 0) PathText.Append(',');
        PathText.Append(name);
    }

    internal static void PoseChanged(Transform node)
    {
        if (!Tracing || node == null) return;
        Frame();
        Changed.Add(node);
    }

    private static string State() => SceneSingleton<CameraStateManager>.i?.currentState?.GetType().Name ?? "none";

    private static void BeforeRender()
    {
        if (!Tracing) return;
        try
        {
            Frame();
            _callbacks++;
            // A native layout pass may request several canvas updates. Keep the final sample,
            // then emit it at end of frame alongside the post-render sample.
            _mapSample = SampleMap("last-canvas");
            _rwrSample = SampleRwr("last-canvas");
            _sampleFrame = Time.frameCount;
        }
        catch (Exception error) { Fail(error); }
    }

    private static IEnumerator FinishFrames()
    {
        while (Tracing)
        {
            yield return EndOfFrame;
            if (!Tracing) break;
            if (_sampleFrame != Time.frameCount) continue; // Count rendered canvas frames only.
            try
            {
                Plugin.Logger.LogInfo(_mapSample);
                Plugin.Logger.LogInfo(_rwrSample);
                Plugin.Logger.LogInfo(SampleMap("end-of-frame"));
                Plugin.Logger.LogInfo(SampleRwr("end-of-frame"));
                _remaining--;
            }
            catch (Exception error) { Fail(error); }
        }
        _endOfFrame = null;
        _remaining = 0;
        Changed.Clear();
        Paths.Clear();
    }

    private static string Prefix(string phase, string element) =>
        $"UI Plus switch-frame: switch={_switch} f={Time.frameCount} phase={phase} element={element} state={State()} canvasCalls={_callbacks} paths=[{PathText}]";

    private static string SampleMap(string phase)
    {
        var map = SceneSingleton<DynamicMap>.i;
        var panel = map != null && map.hudMapAnchor != null ? map.hudMapAnchor.parent as RectTransform : null;
        var backing = panel != null ? panel.GetComponent<Graphic>() : null;
        var customBacking = panel != null ? panel.Find("UI Plus Backing")?.GetComponent<Graphic>() : null;
        return Prefix(phase, "map") + Geometry(panel) + Presentation(panel) +
            $" panelBacking=[{Visibility(backing)}] customBacking=[{Visibility(customBacking)}] pictureBacking=[{Visibility(map != null ? map.mapBackground : null)}]" +
            $" mapRoot=[{Geometry(map != null ? map.transform as RectTransform : null)}{Presentation(map != null ? map.transform : null)}]" +
            $" image=[{Geometry(map != null && map.mapImage != null ? map.mapImage.transform as RectTransform : null)}]";
    }

    private static string SampleRwr(string phase)
    {
        var scope = RwrCompat.DiagnosticScope;
        var alerts = RwrCompat.DiagnosticAlerts;
        return Prefix(phase, "rwr") + Geometry(scope) + Presentation(scope) +
            $" scopeBacking=[{Visibility(scope != null ? scope.GetComponent<Graphic>() : null)}]" +
            $" alerts=[{Geometry(alerts)}{Presentation(alerts)}]";
    }

    private static string Presentation(Transform node) =>
        $" poseApplied={node != null && Changed.Contains(node)} anyPoseApplied={Changed.Count > 0} source=[{HudPresentation.DescribePose(node)}]";

    private static string Geometry(RectTransform rect)
    {
        if (rect == null) return " missing";
        var canvas = rect.GetComponentInParent<Canvas>();
        var root = canvas != null ? canvas.rootCanvas : null;
        var main = SceneSingleton<CameraStateManager>.i?.mainCamera;
        Camera camera = root != null && root.renderMode != RenderMode.ScreenSpaceOverlay ? root.worldCamera : null;
        rect.GetWorldCorners(Corners);
        string corners = "";
        for (int i = 0; i < 4; i++)
            corners += (i == 0 ? "" : "/") + RectTransformUtility.WorldToScreenPoint(camera, Corners[i]).ToString("F3");
        return $" node={rect.name}#{rect.GetInstanceID()} parent={rect.parent?.name ?? "none"}#{(rect.parent != null ? rect.parent.GetInstanceID() : 0)}" +
            $" active={rect.gameObject.activeInHierarchy} ap={rect.anchoredPosition.ToString("F3")} size={rect.sizeDelta.ToString("F3")}" +
            $" scale={rect.localScale.ToString("F3")} lossy={rect.lossyScale.ToString("F3")} corners=[{corners}]" +
            $" canvas={(root != null ? root.GetInstanceID() : 0)} mode={root?.renderMode} factor={root?.scaleFactor:F3}" +
            $" canvasRect={(root != null ? (root.transform as RectTransform)?.rect.ToString("F3") : "none")}" +
            $" mainCameraRect={(main != null ? main.pixelRect.ToString("F3") : "none")}";
    }

    private static string Visibility(Graphic graphic)
    {
        if (graphic == null) return "missing";
        bool visible = graphic.isActiveAndEnabled && !graphic.canvasRenderer.cull &&
            graphic.color.a * graphic.canvasRenderer.GetAlpha() * graphic.canvasRenderer.GetInheritedAlpha() > 0.001f;
        return $"visible={visible},enabled={graphic.enabled},culled={graphic.canvasRenderer.cull},colour={graphic.color},rendererAlpha={graphic.canvasRenderer.GetAlpha():F3},inheritedAlpha={graphic.canvasRenderer.GetInheritedAlpha():F3}";
    }

    private static void Fail(Exception error)
    {
        _remaining = 0;
        if (_reportedFailure) return;
        _reportedFailure = true;
        Plugin.Logger.LogWarning("UI Plus switch-frame: trace stopped: " + error.Message);
    }

    [HarmonyPatch(typeof(DynamicMap), nameof(DynamicMap.Minimize))]
    private static class Minimize
    {
        private static void Postfix() => Path("DynamicMap.Minimize");
    }

    [HarmonyPatch(typeof(DynamicMap), nameof(DynamicMap.Maximize))]
    private static class Maximize
    {
        private static void Postfix() => Path("DynamicMap.Maximize");
    }

    [HarmonyPatch(typeof(FlightHud), nameof(FlightHud.EnableCanvas))]
    private static class FlightCanvas
    {
        private static void Postfix() => Path("FlightHud.EnableCanvas");
    }

    [HarmonyPatch(typeof(HUDAppManager), nameof(HUDAppManager.RefreshSettings))]
    private static class Settings
    {
        private static void Postfix() => Path("HUDAppManager.RefreshSettings");
    }

    [HarmonyPatch(typeof(DynamicMap), "CenterMinimizedMap")]
    private static class CenterMap
    {
        private static void Postfix() => Path("DynamicMap.CenterMinimizedMap");
    }
}
