using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace UIPlus.Helpers;

// Keep the last completed custom layout through native camera/canvas refreshes. This pass
// only restores geometry, so input, message timers and zoom interpolation run once in LateUpdate.
internal static class HudPresentation
{
    private readonly struct Pose
    {
        internal readonly Transform Node, Parent;
        private readonly Vector3 _position, _scale;
        private readonly Quaternion _rotation;
        private readonly Vector2 _anchorsMin, _anchorsMax, _pivot, _size;
        private readonly Vector3 _anchoredPosition;

        internal Pose(Transform node)
        {
            Node = node;
            Parent = node.parent;
            _position = node.localPosition;
            _rotation = node.localRotation;
            _scale = node.localScale;
            _anchorsMin = _anchorsMax = _pivot = _size = default;
            _anchoredPosition = default;
            if (node is not RectTransform rect) return;
            _anchorsMin = rect.anchorMin;
            _anchorsMax = rect.anchorMax;
            _pivot = rect.pivot;
            _size = rect.sizeDelta;
            _anchoredPosition = rect.anchoredPosition3D;
        }

        internal bool Apply()
        {
            if (Node == null || Parent == null) return false;
            bool changed = Node.parent != Parent || Node.localRotation != _rotation || Node.localScale != _scale;
            if (Node.parent != Parent) Node.SetParent(Parent, false);
            if (Node is RectTransform rect)
            {
                changed |= rect.anchorMin != _anchorsMin || rect.anchorMax != _anchorsMax || rect.pivot != _pivot ||
                    rect.sizeDelta != _size || rect.anchoredPosition3D != _anchoredPosition;
                if (rect.anchorMin != _anchorsMin) rect.anchorMin = _anchorsMin;
                if (rect.anchorMax != _anchorsMax) rect.anchorMax = _anchorsMax;
                if (rect.pivot != _pivot) rect.pivot = _pivot;
                if (rect.sizeDelta != _size) rect.sizeDelta = _size;
                if (rect.anchoredPosition3D != _anchoredPosition) rect.anchoredPosition3D = _anchoredPosition;
            }
            else if (Node.localPosition != _position) { Node.localPosition = _position; changed = true; }
            if (Node.localRotation != _rotation) Node.localRotation = _rotation;
            if (Node.localScale != _scale) Node.localScale = _scale;
            return changed;
        }

        internal string Describe() => $"parent={Parent?.name ?? "null"},ap={_anchoredPosition.ToString("F3")},size={_size.ToString("F3")},scale={_scale.ToString("F3")}";
    }

    private static readonly List<Pose> Poses = new(64);
    private static readonly List<Pose> RwrPoses = new(32);
    private static DynamicMap _map;
    private static Aircraft _aircraft;
    private static HudStyle _style;
    private static Graphic _background;
    private static Color _backgroundColour;
    private static bool _applying;
    private static int _captureFrame = -1;
    private static string _captureState;
    private static Aircraft _rwrAircraft;
    private static HudStyle _rwrStyle;
    private static DynamicMap _rwrMap;
    private static int _rwrCaptureFrame = -1;
    private static string _rwrCaptureState;
    private static bool _applyingRwr;
    private static Transform _rwrScope, _rwrPanel;
    private static bool _rwrMapEnabled;

    internal static string DescribePose(Transform node)
    {
        if (node == null) return "none";
        foreach (var pose in RwrPoses)
            if (pose.Node == node) return $"RwrCompat-completed f={_rwrCaptureFrame},state={_rwrCaptureState},{pose.Describe()}";
        foreach (var pose in Poses)
            if (pose.Node == node) return $"f={_captureFrame},state={_captureState},{pose.Describe()}";
        return $"none(last-capture={_captureFrame},state={_captureState},count={Poses.Count})";
    }

    internal static void Capture()
    {
        var cam = SceneSingleton<CameraStateManager>.i;
        if (!Allowed(cam) || cam.followingUnit is not Aircraft aircraft)
        {
            Clear();
            return;
        }
        // A view transition can temporarily disable the native canvas. Retain the last
        // completed layout until the same aircraft/style has a custom canvas again.
        if (!ArcadeHud.PresentationReady(cam)) return;
        Poses.Clear();
        _background = null;
        _map = SceneSingleton<DynamicMap>.i;
        _aircraft = aircraft;
        _style = HudElementPositions.Style.Value;
        _captureFrame = Time.frameCount;
        _captureState = HudSwitchFrames.Enabled ? cam.currentState?.GetType().Name : "untraced";
        HudSwitchFrames.Path("HudPresentation.Capture");
        if (_map != null && Plugin.Map.Value)
        {
            Remember(_map.hudMapAnchor != null ? _map.hudMapAnchor.parent : null);
            Remember(_map.hudMapAnchor);
            Remember(_map.transform);
            Remember(_map.mapScaleCenter != null ? _map.mapScaleCenter.transform : null);
            Remember(_map.mapBackground != null ? _map.mapBackground.transform : null);
            Remember(_map.mapImage != null ? _map.mapImage.transform : null);
            _background = _map.mapBackground;
            if (_background != null) _backgroundColour = _background.color;
        }
    }

    internal static void CaptureRwr()
    {
        var cam = SceneSingleton<CameraStateManager>.i;
        if (!Allowed(cam) || !ArcadeHud.PresentationReady(cam) || cam.followingUnit is not Aircraft aircraft) return;
        // Called directly from the successful placement branch, before any external reset.
        RwrPoses.Clear();
        _rwrAircraft = aircraft;
        _rwrStyle = HudElementPositions.Style.Value;
        _rwrMap = SceneSingleton<DynamicMap>.i;
        _rwrScope = RwrCompat.DiagnosticScope;
        _rwrPanel = RwrCompat.DiagnosticAlerts;
        _rwrMapEnabled = Plugin.Map.Value;
        _rwrCaptureFrame = Time.frameCount;
        _rwrCaptureState = HudSwitchFrames.Enabled ? cam.currentState?.GetType().Name : "untraced";
        RwrCompat.RememberPresentation();
        HudSwitchFrames.Path("RwrCompat.CaptureCompleted");
    }

    internal static void RememberRwr(Transform node)
    {
        if (node == null) return;
        foreach (var pose in RwrPoses) if (pose.Node == node) return;
        RwrPoses.Add(new Pose(node));
    }

    internal static void ReapplyRwr()
    {
        if (_applyingRwr || RwrPoses.Count == 0 || !RwrCompat.Active || !ArcadeHud.RwrOnMap) return;
        var cam = SceneSingleton<CameraStateManager>.i;
        if (!Allowed(cam) || cam.followingUnit != _rwrAircraft || HudElementPositions.Style.Value != _rwrStyle ||
            SceneSingleton<DynamicMap>.i != _rwrMap || RwrCompat.DiagnosticScope != _rwrScope ||
            RwrCompat.DiagnosticAlerts != _rwrPanel || Plugin.Map.Value != _rwrMapEnabled) return;
        _applyingRwr = true;
        try
        {
            foreach (var pose in RwrPoses)
                if (pose.Apply()) HudSwitchFrames.PoseChanged(pose.Node);
        }
        finally { _applyingRwr = false; }
    }

    internal static void Remember(Transform node)
    {
        if (node == null) return;
        foreach (var pose in Poses) if (pose.Node == node) return;
        Poses.Add(new Pose(node));
    }

    private static bool Allowed(CameraStateManager cam) => !LegacyHudMode.Physical && HudViewPolicy.HoldsCustomLayout(
        Plugin.IsActive, HudElementPositions.Style != null && HudElementPositions.Style.Value != HudStyle.Native,
        HudViews.Showing(cam), DynamicMap.mapMaximized, HudHide.Hidden);

    internal static void Reapply()
    {
        ReapplyRwr();
        if (_applying || Poses.Count == 0) return;
        var cam = SceneSingleton<CameraStateManager>.i;
        if (!Allowed(cam) || cam.followingUnit != _aircraft || HudElementPositions.Style.Value != _style ||
            SceneSingleton<DynamicMap>.i != _map) return;
        _applying = true;
        try
        {
            foreach (var pose in Poses)
                if (pose.Apply()) HudSwitchFrames.PoseChanged(pose.Node);
            if (_background != null && _background.color != _backgroundColour)
            {
                _background.color = _backgroundColour;
                HudSwitchFrames.PoseChanged(_background.transform);
            }
            // A native RefreshSettings restores attachment parents, including on the switch frame.
            if (HudViews.CameraAttached(cam)) HudElements.AttachToCamera(cam, HudViews.IsHudView(cam));
        }
        finally { _applying = false; }
    }

    internal static void Clear()
    {
        Poses.Clear();
        RwrPoses.Clear();
        _rwrAircraft = null;
        _rwrMap = null;
        _rwrScope = _rwrPanel = null;
        _background = null;
        _map = null;
        _aircraft = null;
    }
}
