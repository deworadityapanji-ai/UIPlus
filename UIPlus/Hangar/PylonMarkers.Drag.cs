using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TMPro;
using UIPlus.Menu;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UIPlus.Hangar;

// Drag a weapon from one pylon to another, right-click a pylon to empty it. Ported from Rusty's loadout changes.
// Nothing changes until the drop, and the drop goes through the game's own weapon dropdown.
internal sealed partial class PylonMarkers
{
    private static readonly FieldInfo ManualView = AccessTools.Field(typeof(CameraSelectionState), "manualViewMode");
    private static readonly Color DropFree = new(0.39f, 0.86f, 0.49f), DropTaken = new(0.29f, 0.64f, 0.74f, 0.7f),
        DropHere = new(0.66f, 1f, 0.76f);
    private static bool _escapeHeld;

    private Slot _dragged;
    private WeaponMount _dragWeapon;
    private WeaponGhost _ghost;
    private PointerEventData _dragPointer;
    private DragReceiver _receiver;
    private RectTransform _caption;
    private TMP_Text _captionText;
    private int[] _choices, _owners;
    private WeaponMount[] _racks;
    private readonly List<PylonCopyRules.Offer> _offers = new();
    private readonly List<Hardpoint> _dropPoints = new();
    private int _over = -1;
    private bool _dragFocused, _heldCamera, _recheck;

    private bool Dragging => _dragged != null;
    internal static bool ConsumesEscape => (_active != null && _active.Dragging) ||
        (_escapeHeld && (_escapeHeld = Input.GetKey(KeyCode.Escape)));

    // Takes over the drag from the marker it began on: a marker that leaves the view is switched off,
    // and Unity would then never deliver the release.
    private sealed class DragReceiver : MonoBehaviour, IDragHandler, IEndDragHandler
    {
        internal PylonMarkers View;
        public void OnDrag(PointerEventData data) { }
        public void OnEndDrag(PointerEventData data)
        {
            if (View != null && data == View._dragPointer) View.Drop();
        }
    }

    private void BeginDrag(Slot slot, Hardpoint point, PointerEventData data)
    {
        // Any drag that starts here is not a click, whatever it turns out to do (right-drag orbits the camera).
        data.eligibleForClick = false;
        if (Dragging || data.button != PointerEventData.InputButton.Left || !HangarList.DragWeapons.Value ||
            HangarList.Typing || WeaponDropdownScroll.CustomOpen || WeaponDropdownScroll.HangarPopup != null) return;
        try
        {
            WeaponMount weapon = slot.Mount;
            if (weapon == null || weapon.Cargo || weapon.Troops || slot.State != PylonState.Loaded ||
                _aircraft == null || _aircraft.networked) return;
            if (point?.GetSpawnedPrefab() == null)
                point = slot.Set.hardpoints.Find(h => h?.transform != null && h.GetSpawnedPrefab() != null);
            if (point == null) return;
            _ghost = WeaponGhost.Create(_aircraft, weapon, point);
            if (_ghost == null) return;
            _dragged = _slots[slot.Owner];
            _dragWeapon = weapon;
            _dragPointer = data;
            _dragFocused = Application.isFocused;
            if (!FindTargets()) { CancelDrag(); return; }
            _receiver ??= _root.gameObject.AddComponent<DragReceiver>();
            _receiver.View = this;
            data.pointerDrag = _receiver.gameObject;
            foreach (Slot each in _slots) each.ShownAtDrag = each.Plate.gameObject.activeSelf;
            HoldCamera(true);
        }
        catch (Exception error) { DragFailed(error); }
    }

    // Which pylons take the dragged weapon, read from the choices the game offers for each.
    private bool FindTargets()
    {
        _recheck = false;
        var mounts = _aircraft != null ? _aircraft.loadout?.mounts : null;
        if (mounts == null || mounts.Count != _slots.Count || mounts[_dragged.Index].WeaponMount != _dragWeapon) return false;
        int count = _slots.Count;
        _choices = new int[count];
        _owners = new int[count];
        _racks = new WeaponMount[count];
        var loaded = new bool[count];
        var blockers = new IReadOnlyList<byte>[count];
        for (int i = 0; i < count; i++)
        {
            Slot slot = _slots[i];
            _owners[i] = slot.Owner;
            _choices[i] = Choice(slot, out _racks[i]);
            loaded[i] = mounts[i].WeaponMount != null;
            blockers[i] = slot.Set.precludingHardpointSets;
        }
        PylonCopyRules.Restrict(_choices, _owners, _racks, loaded, blockers);
        return true;
    }

    private int Choice(Slot slot, out WeaponMount rack)
    {
        rack = null;
        TMP_Dropdown dropdown = slot.Dropdown;
        if (dropdown == null || !dropdown.interactable || slot.State == PylonState.Blocked ||
            slot.Set.hardpoints == null || slot.Set.hardpoints.Count == 0 ||
            (slot.Owner == slot.Index && (!dropdown.isActiveAndEnabled || !dropdown.IsInteractable())) ||
            !StockLoadout.TryOptions(slot.Selector, dropdown, out var options)) return -1;
        _offers.Clear();
        foreach (var (_, mount) in options)
            _offers.Add(new PylonCopyRules.Offer(mount != null && mount == _dragWeapon,
                SameWeapon(mount), mount != null ? mount.ammo : 0));
        int best = PylonCopyRules.Best(_offers, _dragWeapon.ammo, HangarList.SnapToPylon.Value);
        if (best < 0) return -1;
        rack = options[best].Mount;
        return options[best].Index;
    }

    private bool SameWeapon(WeaponMount mount)
    {
        WeaponInfo info = _dragWeapon.info;
        return mount != null && info != null && mount.info == info && mount.prefab != null &&
            (info.missile || info.bomb || info.glideBomb) &&
            !mount.Cargo && !mount.Troops && !mount.turret && !mount.countermeasure;
    }

    private bool Takes(int owner) => owner >= 0 && owner != _dragged.Index && _choices[owner] >= 0;
    private bool ShowWhileDragging(Slot owner) => !Dragging || owner == _dragged || Takes(owner.Index);

    private Color? DropColour(Slot owner) => !Dragging || owner == _dragged ? null :
        owner.Index == _over ? DropHere : owner.State == PylonState.Loaded ? DropTaken : DropFree;

    // Before the markers are drawn, so they show this frame's target.
    private void TickDrag(Camera camera, bool popup)
    {
        if (!Dragging) return;
        try
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                _escapeHeld = true;
                CancelDrag();
                return;
            }
            if (popup || HangarList.Typing || !HangarList.DragWeapons.Value || (_dragFocused && !Application.isFocused) ||
                (_recheck && !FindTargets())) { CancelDrag(); return; }
            int target = Target();
            _over = Takes(target) ? target : -1;
            int mounted = HangarList.SnapToPylon.Value ? _over : -1;
            _dropPoints.Clear();
            if (mounted >= 0)
                foreach (Slot slot in _slots)
                    if (slot.Owner == mounted && slot.Set.hardpoints != null) _dropPoints.AddRange(slot.Set.hardpoints);
            _ghost.Tick(camera, _dragPointer.position, mounted, mounted >= 0 ? _racks[mounted] : null, _dropPoints);
            DrawCaption();
        }
        catch (Exception error) { DragFailed(error); }
    }

    private int Target()
    {
        GameObject hit = _dragPointer.pointerCurrentRaycast.gameObject;
        if (hit != null)
        {
            foreach (Slot slot in _slots)
                if (hit.transform.IsChildOf(slot.Plate) || hit.transform.IsChildOf(slot.Selector.transform)) return slot.Owner;
            if (hit.GetComponentInParent<Selectable>() != null) return -1;
        }
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, _dragPointer.position, UiCamera, out Vector2 at))
            return -1;
        float reach = 13f * _scale * (HangarList.SnapToPylon.Value ? 2.5f : 1f), best = reach * reach;
        int nearest = -1;
        foreach (Marker marker in _markers)
        {
            if (!marker.Dot.gameObject.activeSelf) continue;
            float distance = (marker.Point - at).sqrMagnitude;
            if (distance > best) continue;
            best = distance;
            nearest = marker.Slot.Owner;
        }
        return nearest;
    }

    // Says what a drop would load, since a snapped rack can hold more or fewer than the one being dragged.
    private void DrawCaption()
    {
        if (_caption == null)
        {
            _caption = TitleMenuLayout.Paint("Drag caption", _root, new Color(0.02f, 0.03f, 0.04f, 0.91f));
            _captionText = HangarUi.Label("", _caption, _slots[0].Weapon, 13f, TitleMenuLayout.Bright);
            _captionText.alignment = TextAlignmentOptions.Midline;
            HangarUi.Stretch(_captionText.rectTransform);
        }
        WeaponMount rack = _over >= 0 ? _racks[_over] : _dragWeapon;
        string text = rack.mountName;
        if (rack != _dragWeapon && rack.ammo != _dragWeapon.ammo) text += $"  ({rack.ammo} instead of {_dragWeapon.ammo})";
        _captionText.fontSize = 13f * _scale;
        _captionText.color = _over >= 0 ? DropHere : TitleMenuLayout.Bright;
        if (_captionText.text != text) _captionText.text = text;
        SetActive(_caption, true);
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, _dragPointer.position, UiCamera, out Vector2 at)) return;
        Vector2 size = new(_captionText.GetPreferredValues(text).x + 16f * _scale, 24f * _scale);
        Rect area = _root.rect;
        at += new Vector2(18f, -34f) * _scale;
        at.x = Mathf.Clamp(at.x, 0f, Mathf.Max(0f, area.width - size.x));
        at.y = Mathf.Clamp(at.y, 0f, Mathf.Max(0f, area.height - size.y));
        Place(_caption, at, size, Vector2.zero);
    }

    private void Drop()
    {
        if (!Dragging) return;
        try
        {
            // Read the loadout again: the choices may have changed since the last look.
            int target = FindTargets() ? Target() : -1;
            if (!Takes(target)) return;
            TMP_Dropdown dropdown = _slots[target].Dropdown;
            int choice = _choices[target];
            CancelDrag();
            if (dropdown.value != choice) dropdown.value = choice;
        }
        catch (Exception error) { DragFailed(error); }
        finally { CancelDrag(); }
    }

    private void CancelDrag()
    {
        _ghost?.Dispose();
        _ghost = null;
        if (_dragPointer != null && _receiver != null && _dragPointer.pointerDrag == _receiver.gameObject)
            _dragPointer.pointerDrag = null;
        _dragged = null;
        _dragWeapon = null;
        _dragPointer = null;
        _over = -1;
        SetActive(_caption, false);
        HoldCamera(false);
    }

    private void DragFailed(Exception error)
    {
        Plugin.Logger.LogWarning($"Weapon drag cancelled. {error.Message}");
        CancelDrag();
    }

    // The preview turns on its own until the player moves the camera. Keep it still under the pointer.
    private void HoldCamera(bool hold)
    {
        var state = SceneSingleton<CameraStateManager>.i != null ? SceneSingleton<CameraStateManager>.i.selectionState : null;
        if (state == null || ManualView == null) { _heldCamera = false; return; }
        if (hold && !(bool)ManualView.GetValue(state))
        {
            ManualView.SetValue(state, true);
            _heldCamera = true;
        }
        else if (!hold && _heldCamera)
        {
            ManualView.SetValue(state, false);
            _heldCamera = false;
        }
    }

    // Right-click. A linked pair empties together, as it does from the dropdown; a split pair only on the side clicked.
    private void Clear(Slot source)
    {
        if (Dragging || !HangarList.DragWeapons.Value || HangarList.Typing || WeaponDropdownScroll.CustomOpen ||
            WeaponDropdownScroll.HangarPopup != null) return;
        Slot slot = _slots[source.Owner];
        if (slot.State != PylonState.Loaded || slot.Dropdown == null || !slot.Dropdown.isActiveAndEnabled ||
            !slot.Dropdown.IsInteractable() || !StockLoadout.TryOptions(slot.Selector, slot.Dropdown, out var options)) return;
        foreach (var (index, mount) in options)
        {
            if (mount != null) continue;
            slot.Dropdown.value = index;
            WeaponPicker.NotifyHover(slot.Selector, null);
            return;
        }
    }

    private void DrawCount(Marker marker)
    {
        WeaponMount mount = marker.Slot.Mount;
        int count = !Dragging && HangarList.WeaponCounts.Value && marker.Slot.State == PylonState.Loaded && mount != null &&
            mount.ammo > 1 && mount.ammo <= 99 && !mount.GunAmmo && !mount.turret && !mount.countermeasure &&
            mount.info != null && !mount.info.gun ? mount.ammo : 0;
        if (count == 0 && marker.Count == null) return;
        if (marker.Count == null)
        {
            marker.Count = HangarUi.Label("", marker.Dot.rectTransform, _slots[0].Weapon, 13f, Color.white);
            marker.Count.fontStyle = FontStyles.Bold;
            marker.Count.overflowMode = TextOverflowModes.Overflow;
        }
        SetActive(marker.Count.rectTransform, count > 0);
        if (count == 0) return;
        if (marker.Shown != count) marker.Count.text = "x" + (marker.Shown = count);
        if (marker.CountScale == _scale) return;
        marker.CountScale = _scale;
        marker.Count.fontSize = 13f * _scale;
        Place(marker.Count.rectTransform, new Vector2(25f, 13f) * _scale, new Vector2(30f, 18f) * _scale, new Vector2(0f, 0.5f));
    }
}
