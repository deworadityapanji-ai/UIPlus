using System.Collections.Generic;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UIPlus.Hangar;

// One wheel read for the visible list, independent of which child the event system hit.
internal sealed class HangarWheel : MonoBehaviour
{
    private static readonly List<HangarWheel> Lists = new();
    private static readonly List<RaycastResult> Hits = new();
    private static PointerEventData _pointer;
    private static EventSystem _events;
    private static Transform _topHit;
    private static int _hitFrame = -1;
    private ScrollRect _scroll;
    private RectTransform _hit;
    private Camera _camera;
    private bool _popup, _startAtTop, _always;
    internal float Step = 48f;

    internal static HangarWheel Attach(ScrollRect scroll, RectTransform hit, bool popup = false, bool always = false,
        bool startAtTop = true)
    {
        var wheel = scroll.GetComponent<HangarWheel>() ?? scroll.gameObject.AddComponent<HangarWheel>();
        wheel._scroll = scroll;
        wheel._hit = hit;
        wheel._popup = popup;
        wheel._always = always;
        wheel._startAtTop = popup && startAtTop;
        var canvas = scroll.GetComponentInParent<Canvas>()?.rootCanvas;
        wheel._camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        if (scroll.verticalScrollbar != null)
            scroll.verticalScrollbar.direction = Scrollbar.Direction.BottomToTop;
        return wheel;
    }

    private void OnEnable() => Lists.Add(this);
    private void OnDisable() => Lists.Remove(this);

    private bool HandlesWheel => _scroll != null && _scroll.isActiveAndEnabled &&
        (!_popup || _always || HangarList.FixWeaponScrolling.Value);

    private static HangarWheel AtPointer()
    {
        if (WeaponDropdownScroll.Open)
        {
            // The stock dropdown blocker also covers the grid underneath the popup.
            for (int i = Lists.Count - 1; i >= 0; i--)
                if (Lists[i]._popup && Lists[i].ContainsMouse()) return Lists[i];
            return null;
        }
        for (int i = Lists.Count - 1; i >= 0; i--)
            if (!Lists[i]._popup && Lists[i].ContainsMouse()) return Lists[i];
        return null;
    }

    private bool ContainsMouse()
    {
        if (!HandlesWheel || _hit == null || Cursor.lockState == CursorLockMode.Locked ||
            !RectTransformUtility.RectangleContainsScreenPoint(_hit, Input.mousePosition, _camera)) return false;
        var events = EventSystem.current;
        if (events == null) return true;
        if (_hitFrame != Time.frameCount || _events != events)
        {
            if (_events != events || _pointer == null)
            {
                _events = events;
                _pointer = new PointerEventData(events);
            }
            _hitFrame = Time.frameCount;
            _pointer.Reset();
            _pointer.position = Input.mousePosition;
            events.RaycastAll(_pointer, Hits);
            _topHit = Hits.Count > 0 ? Hits[0].gameObject.transform : null;
            Hits.Clear();
        }
        // A modal above the hangar owns the wheel even when it overlaps the grid.
        return _topHit == null || _topHit.IsChildOf(_hit);
    }

    internal static bool ConsumesWheel => Input.mouseScrollDelta.y != 0f && AtPointer() != null;

    private void LateUpdate()
    {
        if (!HandlesWheel) return;
        if (_startAtTop)
        {
            _startAtTop = false;
            _scroll.verticalNormalizedPosition = 1f;
        }
        float wheel = Input.mouseScrollDelta.y;
        if (wheel == 0f || AtPointer() != this || _scroll.content == null) return;
        RectTransform viewport = _scroll.viewport != null ? _scroll.viewport : (RectTransform)_scroll.transform;
        float overflow = _scroll.content.rect.height - viewport.rect.height;
        if (overflow <= 0f) return;
        _scroll.StopMovement();
        _scroll.verticalNormalizedPosition = HangarListOptions.WheelPosition(_scroll.verticalNormalizedPosition, wheel, Step, overflow);
    }

    [HarmonyPatch(typeof(ScrollRect), nameof(ScrollRect.OnScroll))]
    private static class SuppressDuplicateWheel
    {
        private static bool Prefix(ScrollRect __instance) =>
            Lists.Count == 0 || !__instance.TryGetComponent(out HangarWheel wheel) || !wheel.HandlesWheel;
    }
}

[HarmonyPatch(typeof(TMP_Dropdown), nameof(TMP_Dropdown.Show))]
internal static class WeaponDropdownScroll
{
    private static TMP_Dropdown _active;
    private static TMP_Dropdown _hangarPopup;
    internal static TMP_Dropdown HangarPopup => _hangarPopup != null && _hangarPopup.isActiveAndEnabled && _hangarPopup.IsExpanded
        ? _hangarPopup : null;
    internal static bool CustomOpen => WeaponPicker.IsOpen || LiveryPicker.IsOpen;
    internal static bool Open => CustomOpen || (_active != null && _active.isActiveAndEnabled && _active.IsExpanded);

    internal static void CloseCustomPickers()
    {
        if (WeaponPicker.IsOpen) WeaponPicker.Current.Close(apply: -1);
        LiveryPicker.Dismiss();
    }

    [HarmonyPriority(Priority.High)]
    private static bool Prefix(TMP_Dropdown __instance) => !LiveryPicker.TryOpen(__instance) && !WeaponPicker.TryOpen(__instance);

    private static void Postfix(TMP_Dropdown __instance, GameObject ___m_Dropdown)
    {
        if (___m_Dropdown == null) return;
        if (__instance.GetComponentInParent<AircraftSelectionMenu>() != null)
        {
            _hangarPopup = __instance;
            PylonMarkers.OnStockPopup(__instance);
        }
        if (__instance.GetComponentInParent<WeaponSelector>() == null) return;
        _active = __instance;
        if (!HangarList.FixWeaponScrolling.Value) return;
        var scroll = ___m_Dropdown.GetComponentInChildren<ScrollRect>();
        if (scroll == null || scroll.content == null || scroll.GetComponent<HangarWheel>() != null) return;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        // The stock handle and sliding area add 20 opposite vertical offsets. Let the
        // ScrollRect size the complete thumb by its visible fraction, retaining the width.
        if (scroll.verticalScrollbar?.handleRect is RectTransform handle && handle.parent is RectTransform slide)
        {
            slide.offsetMin = new Vector2(slide.offsetMin.x, 0f);
            slide.offsetMax = new Vector2(slide.offsetMax.x, 0f);
            handle.sizeDelta = new Vector2(handle.sizeDelta.x, 0f);
        }
        HangarWheel.Attach(scroll, (RectTransform)___m_Dropdown.transform, popup: true);
    }
}
