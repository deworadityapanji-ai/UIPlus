using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace UIPlus.Helpers;

// Styles may mark a group (or a child of it) for the stock instrument unfold sequence.
internal sealed class HudBootPart : MonoBehaviour
{
    internal HudBootStage Stage;
    internal static void Mark(Transform node, HudBootStage stage)
    {
        if (node == null) return;
        var part = node.GetComponent<HudBootPart>();
        if (part == null) part = node.gameObject.AddComponent<HudBootPart>();
        part.Stage = stage;
    }
}

internal static class HudBootAnimation
{
    private sealed class Entry
    {
        internal Transform Node, Parent;
        internal CanvasGroup Group;
        internal bool OwnGroup;
        internal Vector3 Position, Scale, Centre;
        internal float Alpha, Angle;
        internal HudBootStage Part;
        internal int Order;
        internal string Title;
    }

    internal static ConfigEntry<HudBootMode> Mode;
    internal static ConfigEntry<bool> AirStart, DebugPlay;
    private static readonly List<Transform> Candidates = new(64);
    private static readonly List<Entry> Entries = new(64);
    private static Aircraft _aircraft, _seenAircraft;
    private static bool _airStartPending;
    private static object _view;
    private static HudCameraView _viewKind;
    private static HudStyle _style;
    private static int _scene, _count;
    private static bool _waiting, _playing, _requested, _applied;
    private static float _time;
    private static HudBootMode _mode, _configuredMode;
    private static readonly HashSet<CanvasGroup> RetiringGroups = new();
    private static HudBootStage _stage;
    private static float _stageProgress;
    private static int _instrument;
    private static GameObject _screen;
    private static RectTransform _screenRect, _fill;
    private static TMP_Text _label;
    private static string _title;
    private static readonly System.Reflection.FieldInfo Pitch = AccessTools.Field(typeof(FlightHud), "pitchCompassCenter");
    private static readonly System.Reflection.FieldInfo Tape = AccessTools.Field(typeof(FlightHud), "compass");
    private static readonly System.Reflection.FieldInfo FlightCanvas = AccessTools.Field(typeof(FlightHud), "canvas");

    internal static void Bind(ConfigFile config)
    {
        Mode = config.Bind("HUD", "Boot animation", HudBootMode.Full, "Full follows the aircraft systems startup; Quick runs at twice the speed without the loading bar; Off reveals the HUD immediately when systems start.");
        AirStart = config.Bind("HUD", "Also on air start", false, "Also animate the HUD when entering an aircraft already in flight.");
        DebugPlay = config.Bind("Debug", "Play boot animation now", false, "Set true to replay the HUD startup in flight. Resets itself immediately.");
        DebugPlay.Value = false;
        SceneManager.activeSceneChanged += SceneChanged;
    }

    private static void SceneChanged(Scene previous, Scene next) => Cancel();

    internal static void Dispose()
    {
        SceneManager.activeSceneChanged -= SceneChanged;
        Cancel();
        RetiringGroups.Clear();
        _seenAircraft = null;
        _airStartPending = false;
    }

    private static bool OwnsHud => Plugin.IsActive && LegacyHudMode.Required && !LegacyHudMode.Physical;

    private static bool CanvasVisible
    {
        get
        {
            var hud = SceneSingleton<FlightHud>.i;
            var canvas = hud != null ? FlightCanvas?.GetValue(hud) as Canvas : null;
            return canvas != null && canvas.isActiveAndEnabled;
        }
    }

    private static bool Allowed(CameraStateManager cam) => OwnsHud && CanvasVisible && cam != null &&
        GameManager.GetLocalAircraft(out var aircraft) && aircraft != null &&
        aircraft.unitState != Unit.UnitState.Destroyed && aircraft.unitState != Unit.UnitState.Abandoned && cam.followingUnit == aircraft &&
        HudViews.Showing(cam) && !HudViews.HudViewSuppressed(cam) && !GameplayUI.GameIsPaused &&
        !HudLayoutEditor.IsOpen && !HudHide.Hidden && !DynamicMap.mapMaximized;

    // Before any layout/editor work. Every offset is transient; snapshots never enter saved layouts.
    internal static void RestoreFrame()
    {
        if (!_applied) return;
        foreach (var entry in Entries)
        {
            if (entry.Node == null) continue;
            if (entry.Node.parent == entry.Parent)
            {
                entry.Node.localPosition = entry.Position;
                entry.Node.localScale = entry.Scale;
            }
            if (entry.Group != null) entry.Group.alpha = entry.Alpha;
        }
        _applied = false;
    }

    internal static void Cancel()
    {
        RestoreFrame();
        foreach (var entry in Entries)
            if (entry.OwnGroup && entry.Group != null)
            {
                RetiringGroups.Add(entry.Group);
                Object.Destroy(entry.Group);
            }
        Entries.Clear();
        _waiting = _playing = _requested = false;
        if (_screen != null) { _screen.SetActive(false); Object.Destroy(_screen); }
        _screen = null;
        _label = null;
        _fill = _screenRect = null;
        _title = null;
    }

    private static void Begin(CameraStateManager cam, bool waiting)
    {
        Cancel();
        if (!Allowed(cam)) return;
        _aircraft = (Aircraft)cam.followingUnit;
        _view = cam.currentState;
        _viewKind = HudViews.Current(cam);
        _style = HudElementPositions.Style.Value;
        _scene = SceneManager.GetActiveScene().handle;
        _mode = _configuredMode = Mode.Value;
        _waiting = waiting;
        _requested = !waiting && _mode != HudBootMode.Off;
        _time = 0;
    }

    internal static void Tick(CameraStateManager cam)
    {
        bool debug = DebugPlay.Value;
        if (debug) DebugPlay.Value = false;
        if (_waiting || _playing || _requested)
        {
            if (!Allowed(cam) || cam.followingUnit != _aircraft || cam.currentState != _view || HudViews.Current(cam) != _viewKind ||
                HudElementPositions.Style.Value != _style || SceneManager.GetActiveScene().handle != _scene || Mode.Value != _configuredMode)
                Cancel();
            else if (_waiting && !BootHandler.IsBooting) Cancel();
        }
        // Observe the local aircraft even when the optional animation is off, to avoid replaying
        // on each view change. A fresh BootHandler.Start explicitly handles cold starts.
        Aircraft local = GameManager.GetLocalAircraft(out var current) ? current : null;
        if (local != _seenAircraft)
        {
            _seenAircraft = local;
            _airStartPending = local != null && AirStart.Value && !local.IsLanded() && !BootHandler.IsBooting;
        }
        // A physical cockpit start belongs to the game. Do not replay it on the first chase switch.
        if (_airStartPending && LegacyHudMode.Physical && HudViews.Current(cam) == HudCameraView.Cockpit
            && cam.followingUnit == local) _airStartPending = false;
        if (_airStartPending && Allowed(cam)) { _airStartPending = false; Begin(cam, false); }
        if (debug)
        {
            Begin(cam, false);
            if (Allowed(cam) && _mode == HudBootMode.Off) { _mode = HudBootMode.Full; _requested = true; }
        }
        if (!_waiting && !_playing && !_requested) return;
        if (_waiting || Entries.Count == 0) Collect();
        if (Entries.Count == 0) return;
        if (_requested)
        {
            _requested = false;
            _playing = true;
            if (_mode == HudBootMode.Full) CreateScreen();
        }
        // Capture only the final layout of this frame, after HudPresentation/editor placement.
        foreach (var entry in Entries)
        {
            if (entry.Node == null) { Cancel(); return; }
            entry.Parent = entry.Node.parent;
            entry.Position = entry.Node.localPosition;
            entry.Scale = entry.Node.localScale;
            entry.Alpha = entry.Group.alpha;
            var canvas = entry.Node.GetComponentInParent<Canvas>();
            Transform reference = canvas != null ? canvas.rootCanvas.transform : entry.Parent;
            Vector3 centre = reference is RectTransform rect ? rect.rect.center : Vector3.zero;
            entry.Centre = entry.Parent != null ? entry.Parent.InverseTransformPoint(reference.TransformPoint(centre)) : Vector3.zero;
            Vector3 offset = reference.InverseTransformPoint(entry.Node.position) - centre;
            entry.Angle = HudBootMath.ClockwiseAngle(offset.x, offset.y);
        }
        // Tie-break by insertion order: List.Sort alone is not stable for coincident instruments.
        if (_time == 0)
        {
            for (int i = 0; i < Entries.Count; i++) Entries[i].Order = i;
            Entries.Sort((a, b) => { int angle = a.Angle.CompareTo(b.Angle); return angle != 0 ? angle : a.Order.CompareTo(b.Order); });
            _count = 0;
            foreach (var entry in Entries) if (entry.Part == HudBootStage.Instruments) entry.Order = _count++;
        }
        if (_playing)
        {
            _time += Time.deltaTime * HudBootMath.Speed(_mode);
            _stage = HudBootMath.Stage(_time, _count, out _stageProgress, out _instrument);
            if (_stage == HudBootStage.Complete) { Cancel(); return; }
        }
        ApplyFrame();
    }

    private static void Add(Transform node, HudBootStage part = HudBootStage.Instruments)
    {
        if (node == null || !node.gameObject.activeInHierarchy) return;
        var marker = node.GetComponent<HudBootPart>();
        if (marker != null) part = marker.Stage;
        foreach (var entry in Entries) if (entry.Node == node) return;
        // Instrument containers may include other registered elements. Animate their outermost
        // container once, while allowing explicitly marked instrument effects beneath it.
        foreach (var candidate in Candidates)
            if (candidate != null && candidate != node && node.IsChildOf(candidate) && marker == null) return;
        var group = node.GetComponent<CanvasGroup>();
        RetiringGroups.RemoveWhere(item => item == null);
        if (group != null && RetiringGroups.Contains(group)) group = null;
        bool own = group == null;
        if (own) group = node.gameObject.AddComponent<CanvasGroup>();
        Entries.Add(new Entry { Node = node, Group = group, OwnGroup = own, Part = part, Title = "SYSTEMS / " + node.name.ToUpperInvariant() });
    }

    private static void Collect()
    {
        Candidates.Clear();
        ArcadeHud.CollectBootElements(Candidates);
        HudElementPositions.CollectBootElements(Candidates);
        HudElements.CollectBootElements(Candidates);
        var hud = SceneSingleton<FlightHud>.i;
        if (hud != null)
        {
            var pitch = Pitch?.GetValue(hud) as GameObject;
            var tape = Tape?.GetValue(hud) as RawImage;
            if (pitch != null) { HudBootPart.Mark(pitch.transform, HudBootStage.Ladder); Candidates.Add(pitch.transform); }
            if (tape != null) { HudBootPart.Mark(tape.transform, HudBootStage.Tape); Candidates.Add(tape.transform); }
        }
        foreach (var node in Candidates) Add(node);
    }

    // Runs again after HudPresentation's render callback, which may restore native transforms.
    internal static void ApplyFrame()
    {
        if (!_waiting && !_playing) return;
        foreach (var entry in Entries)
        {
            if (entry.Node == null || entry.Group == null) continue;
            float p = _waiting ? 0 : HudBootMath.Reveal(_stage, _stageProgress, _instrument, entry.Part, entry.Order);
            float size = Mathf.Lerp(0.001f, 1, p);
            Vector3 scale = entry.Scale;
            if (entry.Part == HudBootStage.Ladder) scale.y *= size;
            else if (entry.Part == HudBootStage.Tape) scale.x *= size;
            else scale *= size;
            entry.Node.localScale = scale;
            entry.Node.localPosition = entry.Part == HudBootStage.Instruments ? Vector3.Lerp(entry.Centre, entry.Position, p) : entry.Position;
            entry.Group.alpha = entry.Alpha * p;
        }
        _applied = true;
        if (_screen == null) return;
        _screenRect.localScale = Vector3.one * Mathf.Lerp(0.001f, 1, HudBootMath.Reveal(_stage, _stageProgress, _instrument, HudBootStage.Screen, 0));
        float progress = _stage < HudBootStage.Instruments ? 0 : _stage > HudBootStage.Instruments ? 1 : (_instrument + _stageProgress) / Math.Max(1, _count);
        _fill.anchorMax = new Vector2(progress, 1);
        string name = "SYSTEMS";
        foreach (var entry in Entries)
            if (entry.Part == HudBootStage.Instruments && entry.Order == _instrument) { name = entry.Title; break; }
        if (_title != name) { _title = name; _label.text = name; }
    }

    internal static void RenderFrame()
    {
        try { ApplyFrame(); }
        catch (Exception e) { Cancel(); Plugin.Logger.LogWarning("HUD boot cancelled: " + e.Message); }
    }

    private static void CreateScreen()
    {
        TMP_Text sample = ArcadeHud.BootTextSample;
        if (sample == null)
            foreach (var entry in Entries)
            {
                sample = entry.Node.GetComponentInChildren<TMP_Text>(true);
                if (sample != null) break;
            }
        if (sample == null) return;
        var canvas = sample.GetComponentInParent<Canvas>();
        if (canvas == null) return;
        _screen = new GameObject("UIPlusBootSystems", typeof(RectTransform));
        _screenRect = (RectTransform)_screen.transform;
        _screenRect.SetParent(canvas.rootCanvas.transform, false);
        _screenRect.anchorMin = _screenRect.anchorMax = _screenRect.pivot = new Vector2(0.5f, 0.5f);
        _screenRect.anchoredPosition = Vector2.zero;
        _screenRect.sizeDelta = new Vector2(310, 48);
        _label = Object.Instantiate(sample, _screenRect);
        _label.name = "Systems";
        _label.gameObject.SetActive(true);
        _label.rectTransform.anchorMin = _label.rectTransform.anchorMax = new Vector2(0.5f, 1);
        _label.rectTransform.pivot = new Vector2(0.5f, 1);
        _label.rectTransform.anchoredPosition3D = Vector3.zero;
        _label.rectTransform.localRotation = Quaternion.identity;
        _label.rectTransform.localScale = Vector3.one;
        _label.rectTransform.sizeDelta = new Vector2(310, 30);
        _label.fontSize = 18;
        _label.enableAutoSizing = false;
        _label.alignment = TextAlignmentOptions.Center;
        _label.raycastTarget = false;
        Color colour = HudElementPositions.Style.Value == HudStyle.Native ? sample.color : ArcadeHud.BootColour;
        if (Mathf.Max(colour.r, Mathf.Max(colour.g, colour.b)) < 0.5f) colour = Color.white;
        colour.a = 1;
        _label.color = colour;
        var bar = new GameObject("LoadingBar", typeof(RectTransform), typeof(Image));
        var rect = (RectTransform)bar.transform;
        rect.SetParent(_screenRect, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0);
        rect.sizeDelta = new Vector2(280, 4);
        bar.GetComponent<Image>().color = new Color(colour.r, colour.g, colour.b, 0.2f);
        bar.GetComponent<Image>().raycastTarget = false;
        var fill = new GameObject("Progress", typeof(RectTransform), typeof(Image));
        _fill = (RectTransform)fill.transform;
        _fill.SetParent(rect, false);
        _fill.anchorMin = Vector2.zero;
        _fill.anchorMax = Vector2.up;
        _fill.offsetMin = _fill.offsetMax = Vector2.zero;
        fill.GetComponent<Image>().color = colour;
        fill.GetComponent<Image>().raycastTarget = false;
    }

    public static object AgenticState() => new
    {
        playing = _playing,
        stage = _waiting ? "Waiting" : _playing ? _stage.ToString() : "Idle",
        progress = _playing ? Mathf.Clamp01(_time / HudBootMath.Duration(_count)) : 0f
    };

    [HarmonyPatch(typeof(BootHandler), "Start")]
    private static class ColdStart
    {
        private static void Postfix()
        {
            try { if (BootHandler.IsBooting && OwnsHud) Begin(SceneSingleton<CameraStateManager>.i, true); }
            catch (Exception e) { Cancel(); Plugin.Logger.LogWarning("HUD boot unavailable: " + e.Message); }
        }
    }

    [HarmonyPatch(typeof(BootHandler), "TryStartHUD")]
    private static class StartHud
    {
        private static void Prefix(bool ___hudStarted)
        {
            try
            {
                if (___hudStarted || !OwnsHud || !_waiting) return;
                _waiting = false;
                _requested = _mode != HudBootMode.Off;
                if (!_requested) Cancel();
            }
            catch (Exception e) { Cancel(); Plugin.Logger.LogWarning("HUD boot unavailable: " + e.Message); }
        }
    }
}
