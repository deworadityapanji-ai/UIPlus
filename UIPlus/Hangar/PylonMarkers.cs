using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using HarmonyLib;
using TMPro;
using UIPlus.Menu;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UIPlus.Hangar;

[DefaultExecutionOrder(150)]
internal sealed partial class PylonMarkers : MonoBehaviour
{
    private sealed class Slot
    {
        internal int Index, Owner;
        internal WeaponSelector Selector;
        internal TMP_Dropdown Dropdown;
        internal HardpointSet Set;
        internal WeaponMount Mount;
        internal PylonState State;
        internal string Name;
        internal RectTransform Plate, Stripe, FirstLine, SecondLine, Tint;
        internal TMP_Text Title, Weapon;
        internal Pointer BarPointer;
        internal Marker Anchor;
        internal float LabelScale, LabelHeight;
        internal PylonSide Side;
        internal PylonLayout.Box NearBox;
        internal bool NearPlaced;
        internal PylonLayout.Box Drawn;
        internal bool ShownAtDrag;
    }

    private sealed class Marker
    {
        internal Slot Slot;
        internal Hardpoint Hardpoint;
        internal Transform World;
        internal PylonDot Dot;
        internal Vector2 Point;
        internal TMP_Text Count;
        internal int Shown;
        internal float CountScale;
    }

    private class Pointer : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        internal PylonMarkers View;
        internal Slot Slot;
        internal bool IsBar;

        public void OnPointerEnter(PointerEventData data)
        {
            if (View != null) View._pointer = this;
        }

        public void OnPointerExit(PointerEventData data)
        {
            if (View != null && View._pointer == this) View._pointer = null;
        }

        public void OnPointerClick(PointerEventData data)
        {
            if (IsBar || View == null || data.dragging) return;
            if (data.button == PointerEventData.InputButton.Left) View.Open(Slot, data.position);
            else if (data.button == PointerEventData.InputButton.Right) View.Clear(Slot);
        }
    }

    // Markers and callouts. The bar's own entries stay plain so they never take a drag from the game.
    private sealed class DragPointer : Pointer, IBeginDragHandler, IDragHandler
    {
        internal Hardpoint Point;
        public void OnBeginDrag(PointerEventData data)
        {
            if (View != null) View.BeginDrag(Slot, Point, data);
        }
        public void OnDrag(PointerEventData data) { }
    }

    private static readonly FieldInfo Info = AccessTools.Field(typeof(AircraftSelectionMenu), "infoPanel");
    private static readonly IComparer<Slot> ByY = Comparer<Slot>.Create((a, b) =>
    {
        int order = a.Anchor.Point.y.CompareTo(b.Anchor.Point.y);
        return order != 0 ? order : a.Index.CompareTo(b.Index);
    });
    private static readonly Vector2 Middle = Vector2.one * 0.5f;
    private static PylonMarkers _active;
    private static bool _loggedError;

    private readonly List<Slot> _slots = new(), _leftColumn = new(), _rightColumn = new();
    private readonly List<Marker> _markers = new();
    private readonly List<Rect> _obstacles = new(8);
    private readonly List<PylonLayout.Box> _nearObstacles = new(), _nearPlaced = new();
    private readonly Vector3[] _corners = new Vector3[4];
    private Camera[] _cameras = Array.Empty<Camera>();
    private float[] _desired = Array.Empty<float>(), _placed = Array.Empty<float>();
    private StockLoadout _stock;
    private LoadoutSelector _selector;
    private AircraftSelectionMenu _menu;
    private AircraftSelectionMenu _panelsFor;
    private IEnumerator _builder;
    private int _buildFrame;
    private Aircraft _aircraft;
    private Canvas _canvas;
    private CanvasGroup _hitGroup, _barGroup;
    private Image _barLining;
    private Color _liningColor;
    private bool _liningHidden;
    private bool _ownBarGroup, _barRaycasts, _dirty, _complete;
    private float _barAlpha, _scale;
    private Color _accent;
    private RectTransform _root, _lines, _bar, _bottom, _top, _left, _right, _inventory, _contribute, _noHangars;
    private Pointer _pointer;
    private Slot _hoverInfo;

    internal static void Install(LoadoutSelector selector)
    {
        if (GameManager.gameState == GameState.Editor || HangarList.NewLoadoutsInstalled()) return;
        using var timing = new UiTiming("hangar pylon install", perf: true);
        var menu = selector.GetComponentInParent<AircraftSelectionMenu>();
        if (menu == null) return;
        var view = selector.GetComponent<PylonMarkers>() ?? selector.gameObject.AddComponent<PylonMarkers>();
        try
        {
            view.Release();
            view._menu = menu;
            view._selector = selector;
            view._stock = new StockLoadout(selector);
            view._aircraft = view._stock.Preview;
            view._bar = view._stock.Bar;
            view._bottom = view._bar != null ? view._bar.parent as RectTransform : null;
            // BottomPanel/Lining is the stock border sprite, a sibling of the loadout bar.
            view._barLining = view._bottom != null ? view._bottom.Find("Lining")?.GetComponent<Image>() : null;
            view._stockInfo = view._bottom != null ? view._bottom.Find("Center") as RectTransform : null;
            view._buildFrame = Time.frameCount + 3;
            view.enabled = true;
            selector.onLoadoutChange += view.Changed;
            _active = view;
        }
        catch (Exception error) { view.Fail(error); }
    }

    internal static void OnStockPopup(TMP_Dropdown dropdown)
    {
        // If the custom picker falls back, its stock clone inherits the bar's CanvasGroup.
        if (_active != null && _active._bar != null && dropdown.transform.IsChildOf(_active._bar))
            _active.HideBar(false);
    }

    private IEnumerator Build()
    {
        long slice = Stopwatch.GetTimestamp();
        var selectors = _stock.Slots;
        var sets = _aircraft.weaponManager?.hardpointSets;
        if (selectors == null || sets == null || selectors.Count != sets.Length ||
            _bar == null || _stock.Livery?.captionText == null)
            throw new InvalidOperationException("The stock hardpoint controls could not be matched.");
        if (sets.Length == 0) yield break;
        _canvas = _menu.GetComponentInParent<Canvas>()?.rootCanvas;
        if (_canvas == null) throw new InvalidOperationException("The hangar canvas was not found.");
        _accent = MenuSettings.ResolveAccent(MenuSettings.Accent.Value);
        TMP_Text font = _stock.Livery.captionText;
        FindPanels();
        _root = HangarUi.Rect("UI Plus pylon markers", _canvas.transform);
        _root.pivot = Vector2.zero;
        _root.gameObject.SetActive(false);
        HangarUi.Stretch(_root);
        Transform sibling = _menu.transform;
        while (sibling.parent != null && sibling.parent != _canvas.transform) sibling = sibling.parent;
        if (sibling.parent == _canvas.transform) _root.SetSiblingIndex(sibling.GetSiblingIndex() + 1);
        _hitGroup = _root.gameObject.AddComponent<CanvasGroup>();
        _lines = HangarUi.Rect("Callout lines", _root);
        _lines.pivot = Vector2.zero;
        HangarUi.Stretch(_lines);
        _desired = new float[sets.Length];
        _placed = new float[sets.Length];
        _complete = true;
        if (HangarBuildBudget.Used(slice)) { yield return null; slice = Stopwatch.GetTimestamp(); }
        for (int i = 0; i < sets.Length; i++)
        {
            var slot = new Slot { Index = i, Owner = i, Selector = selectors[i], Set = sets[i] };
            if (slot.Selector == null || slot.Set == null) throw new InvalidOperationException("A stock hardpoint is missing its selector.");
            slot.Dropdown = StockLoadout.Dropdown(slot.Selector);
            _slots.Add(slot);
            BuildPlate(slot, font);
            slot.BarPointer = MakePointer(slot.Selector.gameObject, slot, bar: true);
            slot.Tint = TitleMenuLayout.Paint("Pylon hover", slot.Selector.transform,
                new Color(_accent.r, _accent.g, _accent.b, 0.15f));
            HangarUi.Stretch(slot.Tint);
            slot.Tint.SetAsFirstSibling();
            slot.Tint.gameObject.SetActive(false);
            bool hasMarker = false;
            if (slot.Set.hardpoints != null)
                foreach (Hardpoint hardpoint in slot.Set.hardpoints)
                {
                    if (hardpoint?.transform == null) continue;
                    var dot = HangarUi.Rect("Hardpoint", _root).gameObject.AddComponent<PylonDot>();
                    dot.raycastTarget = true;
                    ((DragPointer)MakePointer(dot.gameObject, slot)).Point = hardpoint;
                    _markers.Add(new Marker { Slot = slot, Hardpoint = hardpoint, World = hardpoint.transform, Dot = dot });
                    hasMarker = true;
                }
            _complete &= hasMarker && slot.Dropdown != null;
            if (HangarBuildBudget.Used(slice)) { yield return null; slice = Stopwatch.GetTimestamp(); }
        }
        _nearObstacles.Capacity = Math.Max(_nearObstacles.Capacity, _markers.Count + 8);
        _nearPlaced.Capacity = Math.Max(_nearPlaced.Capacity, _slots.Count);
        _dirty = true;
    }

    private void FindPanels()
    {
        if (_panelsFor == _menu) return;
        _panelsFor = _menu;
        var panels = HangarHierarchy.For(_menu);
        _top = panels.Named("TopPanel");
        _left = panels.Named("LeftPanel");
        _right = panels.Named("RightPanel");
        _inventory = panels.Named("InventoryMenu");
        _contribute = panels.Named("ContributePanel");
        _noHangars = panels.Named("noHangarsPanel");
        _right ??= Info?.GetValue(_menu) as RectTransform;
    }


    private void BuildPlate(Slot slot, TMP_Text font)
    {
        slot.FirstLine = TitleMenuLayout.Paint("Leader start", _lines, new Color(0.73f, 0.79f, 0.81f, 0.63f));
        slot.SecondLine = TitleMenuLayout.Paint("Leader elbow", _lines, new Color(0.73f, 0.79f, 0.81f, 0.63f));
        slot.Plate = TitleMenuLayout.Paint("Pylon callout", _root, new Color(1f, 1f, 1f, 0.25f));
        slot.Plate.GetComponent<Image>().raycastTarget = true;
        MakePointer(slot.Plate.gameObject, slot);
        var surface = TitleMenuLayout.Paint("Plate", slot.Plate, new Color(0.02f, 0.03f, 0.04f, 0.91f));
        HangarUi.Stretch(surface, 1f, 1f, 1f, 1f);
        slot.Stripe = TitleMenuLayout.Paint("Accent", slot.Plate, _accent);
        slot.Stripe.anchorMin = Vector2.zero;
        slot.Stripe.anchorMax = Vector2.up;
        slot.Stripe.pivot = new Vector2(0f, 0.5f);
        slot.Stripe.anchoredPosition = Vector2.zero;
        slot.Title = HangarUi.Label("", slot.Plate, font, 11f, TitleMenuLayout.Dim);
        slot.Title.characterSpacing = 1.7f;
        slot.Weapon = HangarUi.Label("", slot.Plate, font, 14f, TitleMenuLayout.Bright);
    }

    private Pointer MakePointer(GameObject target, Slot slot, bool bar = false)
    {
        Pointer pointer = bar ? target.AddComponent<Pointer>() : target.AddComponent<DragPointer>();
        pointer.View = this;
        pointer.Slot = slot;
        pointer.IsBar = bar;
        return pointer;
    }

    private void Changed() => _dirty = _recheck = true;

    private void LateUpdate()
    {
        try { Draw(); }
        catch (Exception error) { Fail(error); }
    }

    private void Draw()
    {
        bool available = _menu != null && _menu.isActiveAndEnabled && _aircraft != null &&
            GameManager.gameState != GameState.Editor;
        WeaponSlotStyle style = PylonLayout.Effective(HangarList.WeaponSlots.Value, HangarList.WeaponPicker.Value, available);
        if (style == WeaponSlotStyle.BottomBar)
        {
            Suspend();
            return;
        }
        if (_root == null && _builder == null)
        {
            if (Time.frameCount < _buildFrame) return;
            if (_aircraft.weaponManager == null || _aircraft.weaponManager.hardpointSets == null ||
                _aircraft.weaponManager.hardpointSets.Length == 0) return;
            _builder = Build();
        }
        if (_builder != null)
        {
            using (new UiTiming("hangar pylon build slice", perf: true))
                if (_builder.MoveNext()) return;
            _builder = null;
        }
        if (Shown(_contribute) || Shown(_noHangars)) { Suspend(); return; }
        Camera camera = WorldCamera();
        if (_root == null || camera == null) { Suspend(); return; }
        SetActive(_root, true);
        TMP_Dropdown stockPopup = WeaponDropdownScroll.HangarPopup;
        WeaponSelector editing = WeaponPicker.EditingSelector;
        bool popup = WeaponDropdownScroll.CustomOpen || stockPopup != null;
        bool only = style == WeaponSlotStyle.PylonMarkersOnly && _complete && stockPopup == null;
        if (!only && stockPopup != null)
            foreach (Slot slot in _slots)
                if (slot.Dropdown == stockPopup) { editing = slot.Selector; break; }
        HideBar(only);
        bool input = !popup && !HangarList.Typing;
        if (_hitGroup.blocksRaycasts != input) _hitGroup.blocksRaycasts = input;
        if (!input || _pointer == null || !_pointer.isActiveAndEnabled || (only && _pointer.IsBar)) _pointer = null;

        RefreshSlots();
        _scale = Mathf.Max(0.01f, _root.rect.height / 1080f);
        TickDrag(camera, popup);
        Slot hovered = Dragging ? _over >= 0 ? _slots[_over] : _dragged :
            _pointer != null ? _slots[_pointer.Slot.Owner] : null;
        if (_hoverInfo != hovered)
        {
            if (input && hovered != null) WeaponPicker.NotifyHover(hovered.Selector, hovered.Mount);
            else if (input && _hoverInfo != null) WeaponPicker.NotifyHover(_hoverInfo.Selector, null);
            _hoverInfo = hovered;
        }
        _obstacles.Clear();
        AddObstacle(_top);
        AddObstacle(_bottom);
        AddObstacle(_left);
        AddObstacle(_right);
        AddObstacle(HangarList.PanelRect);
        AddObstacle(_inventory);
        _leftColumn.Clear();
        _rightColumn.Clear();
        foreach (Slot slot in _slots)
        {
            slot.Anchor = null;
            SetActive(slot.Tint, !only && (slot == hovered || slot.Selector == editing));
        }
        if (!Project(camera, _aircraft.transform.position, out Vector2 centre)) centre = _root.rect.center;
        Vector2 markerSize = Vector2.one * (26f * _scale);
        foreach (Marker marker in _markers)
        {
            Slot own = marker.Slot, owner = _slots[own.Owner];
            bool visible = ShowWhileDragging(owner) && (!popup || owner.Selector == editing) && marker.World != null &&
                Project(camera, marker.World.position, out marker.Point) && !BehindControls(marker.Point);
            SetActive(marker.Dot.rectTransform, visible);
            if (!visible) continue;
            var state = owner.State == PylonState.Blocked ? owner.State : own.State;
            marker.Dot.SetAppearance(state, owner == hovered || owner.Selector == editing, _accent,
                DropColour(owner));
            DrawCount(marker);
            Place(marker.Dot.rectTransform, marker.Point, markerSize, Middle);
            if (owner.Anchor == null || (owner.Anchor.Slot != owner && own == owner))
                owner.Anchor = marker;
        }
        PylonLabelStyle labels = HangarList.PylonLabels.Value;
        bool near = labels == PylonLabelStyle.NearPylons;
        foreach (Slot slot in _slots)
        {
            if (slot.Anchor == null || labels == PylonLabelStyle.Hidden)
            {
                SetPlate(slot, false);
                slot.NearPlaced = false;
                slot.Anchor = null;
                continue;
            }
            if (Dragging)
            {
                // Labels stay put while others are hidden, so the one being aimed at does not move away.
                SetPlate(slot, slot.ShownAtDrag);
                if (slot.ShownAtDrag)
                    DrawPlate(slot, slot.Drawn.X, slot.Drawn.Y, slot.Drawn.Width, slot.Drawn.Height, hovered, editing);
                continue;
            }
            if (near) continue;
            slot.NearPlaced = false;
            var column = PylonLayout.IsLeft(slot.Anchor.Point.x, centre.x) ? _leftColumn : _rightColumn;
            column.Add(slot);
        }
        if (Dragging) return;
        var safe = SafeArea();
        if (near) PlaceNear(safe, centre, hovered, editing);
        else
        {
            float width = Mathf.Min(170f * _scale, (safe.Width - 10f * _scale) * 0.5f);
            DrawColumn(_leftColumn, safe.X, width, safe.Y, safe.Top, hovered, editing);
            DrawColumn(_rightColumn, safe.Right - width, width, safe.Y, safe.Top, hovered, editing);
        }
    }

    private void RefreshSlots()
    {
        var loadout = _aircraft.loadout;
        for (int i = 0; i < _slots.Count; i++)
        {
            Slot slot = _slots[i];
            bool follower = i > 0 && slot.Set.SymmetryWithPrev && !slot.Selector.gameObject.activeSelf;
            int owner = follower ? _slots[i - 1].Owner : i;
            if (slot.Owner != owner) _dirty = true;
            slot.Owner = owner;
            if (!follower && i + 1 < _slots.Count && _slots[i + 1].Set.SymmetryWithPrev &&
                !_slots[i + 1].Selector.gameObject.activeSelf && !string.IsNullOrEmpty(slot.Set.SymmetryName))
                slot.Name = slot.Set.SymmetryName;
            else slot.Name = slot.Set.name;
        }
        if (!_dirty) return;
        _dirty = false;
        foreach (Slot slot in _slots)
        {
            bool haveLoadout = loadout?.mounts != null;
            slot.Mount = haveLoadout && slot.Index < loadout.mounts.Count ? loadout.mounts[slot.Index].WeaponMount : null;
            bool blocked = haveLoadout && slot.Set.precludingHardpointSets != null && slot.Set.BlockedByOtherHardpoint(loadout);
            slot.State = PylonLayout.State(slot.Mount != null, blocked);
            slot.Title.text = (slot.Name ?? "Pylon").ToUpperInvariant();
            slot.Weapon.text = blocked ? "Blocked" : slot.Mount != null ? slot.Mount.mountName : "Empty";
            slot.Weapon.color = blocked ? new Color(0.85f, 0.51f, 0.48f) : TitleMenuLayout.Bright;
        }
    }

    private PylonLayout.Box SafeArea()
    {
        float w = _root.rect.width, h = _root.rect.height, s = _scale;
        float left = 14f * s, right = w - 14f * s;
        float bottom = 138f * s, top = h - 150f * s;
        if (Bounds(_bottom, out Rect bottomPanel)) bottom = Mathf.Max(bottom, bottomPanel.yMax + 9f * s);
        if (Bounds(_top, out Rect topPanel) && topPanel.center.y > h * 0.5f)
            top = Mathf.Min(top, topPanel.yMin - 9f * s);
        if (Bounds(_right, out Rect rightPanel) && rightPanel.center.x > w * 0.6f)
            right = Mathf.Min(right, rightPanel.xMin - 10f * s);
        else right -= 142f * s;
        if (Bounds(HangarList.PanelRect, out Rect list))
        {
            if (list.center.x < w * 0.35f && list.height > h * 0.35f)
                left = Mathf.Max(left, list.xMax + 10f * s);
        }
        return new PylonLayout.Box(left, bottom, right - left, top - bottom);
    }

    private void PlaceNear(PylonLayout.Box safe, Vector2 centre, Slot hovered, WeaponSelector editing)
    {
        _nearObstacles.Clear();
        _nearPlaced.Clear();
        foreach (Rect rect in _obstacles)
            _nearObstacles.Add(new PylonLayout.Box(rect.xMin, rect.yMin, rect.width, rect.height));
        float s = _scale, dot = 13f * s, gap = 4f * s;
        foreach (Marker marker in _markers)
            if (marker.Dot.gameObject.activeSelf)
                _nearObstacles.Add(new PylonLayout.Box(marker.Point.x - dot, marker.Point.y - dot, dot * 2f, dot * 2f));

        float width = Mathf.Min(158f * s, safe.Width * 0.45f);
        foreach (Slot slot in _slots)
        {
            if (slot.Anchor == null) continue;
            Vector2 point = slot.Anchor.Point;
            slot.Side = PylonLayout.Side(point.x - centre.x, point.y - centre.y, s, slot.Side);
            var desired = PylonLayout.Near(point.x, point.y, width, 38f * s, 54f * s, slot.Side);
            var sameSide = PylonLayout.OnSide(safe, point.x, point.y, dot, slot.Side);
            PylonLayout.Box boxOnSide = default;
            bool fit = width >= 60f * s && (
                PylonLayout.TryNear(desired, sameSide, _nearObstacles, _nearPlaced, gap, out boxOnSide) ||
                PylonLayout.TryNear(desired, safe, _nearObstacles, _nearPlaced, gap, out boxOnSide));
            SetPlate(slot, fit);
            if (!fit) { slot.NearPlaced = false; continue; }
            if (slot.NearPlaced)
            {
                var smooth = PylonLayout.Damp(slot.NearBox, boxOnSide, Time.unscaledDeltaTime);
                if (PylonLayout.Fits(smooth, safe, _nearObstacles, _nearPlaced, gap)) boxOnSide = smooth;
            }
            slot.NearBox = boxOnSide;
            slot.NearPlaced = true;
            _nearPlaced.Add(boxOnSide);
            DrawPlate(slot, boxOnSide.X, boxOnSide.Y, boxOnSide.Width, boxOnSide.Height, hovered, editing);
        }
    }

    private void DrawColumn(List<Slot> slots, float x, float width, float bottom, float top, Slot hovered, WeaponSelector editing)
    {
        slots.Sort(ByY);
        float s = _scale, gap = 4f * s, minHeight = 17f * s;
        float mid = _root.rect.height * 0.5f;
        foreach (Rect obstacle in _obstacles)
        {
            if (x + width <= obstacle.xMin || x >= obstacle.xMax || obstacle.yMin >= top || obstacle.yMax <= bottom)
                continue;
            if (obstacle.center.y >= mid) top = Mathf.Min(top, obstacle.yMin - gap);
            else bottom = Mathf.Max(bottom, obstacle.yMax + gap);
        }
        int count = width < 60f * s ? 0 : Mathf.Min(slots.Count,
            Mathf.Max(0, Mathf.FloorToInt((top - bottom + gap) / (minHeight + gap))));
        float height = PylonLayout.PlateHeight(top - bottom, count, 38f * s, gap);
        for (int i = 0; i < count; i++) _desired[i] = slots[i].Anchor.Point.y;
        PylonLayout.Arrange(_desired, _placed, count, bottom + height * 0.5f, top - height * 0.5f, height + gap);
        for (int i = 0; i < slots.Count; i++)
        {
            Slot slot = slots[i];
            SetPlate(slot, i < count);
            if (i >= count) continue;
            DrawPlate(slot, x, _placed[i] - height * 0.5f, width, height, hovered, editing);
        }
    }

    private void DrawPlate(Slot slot, float x, float y, float width, float height, Slot hovered, WeaponSelector editing)
    {
        float s = _scale;
        slot.Drawn = new PylonLayout.Box(x, y, width, height);
        Place(slot.Plate, new Vector2(x, y), new Vector2(width, height), Vector2.zero);
        SetActive(slot.Stripe, slot == hovered || slot.Selector == editing);
        if (slot.LabelScale != s || slot.LabelHeight != height)
        {
            slot.LabelScale = s;
            slot.LabelHeight = height;
            slot.Stripe.sizeDelta = new Vector2(3f * s, 0f);
            slot.Title.fontSize = Mathf.Min(11f * s, height * 0.30f);
            slot.Weapon.fontSize = Mathf.Min(14f * s, height * 0.37f);
            TextLine(slot.Title.rectTransform, 0.48f, 1f);
            TextLine(slot.Weapon.rectTransform, 0f, 0.56f);
        }
        Vector2 marker = slot.Anchor.Point;
        Vector2 end, elbow;
        if (marker.x >= x && marker.x <= x + width && (marker.y < y || marker.y > y + height))
        {
            float direction = marker.y < y ? -1f : 1f;
            end = new Vector2(x + width * 0.5f, direction < 0f ? y : y + height);
            elbow = end + new Vector2(0f, direction * 14f * s);
        }
        else
        {
            float direction = marker.x > x + width * 0.5f ? 1f : -1f;
            end = new Vector2(direction < 0f ? x : x + width, y + height * 0.5f);
            elbow = end + new Vector2(direction * 14f * s, 0f);
        }
        Line(slot.FirstLine, marker, elbow);
        Line(slot.SecondLine, elbow, end);
    }

    private void TextLine(RectTransform rect, float from, float to)
    {
        rect.anchorMin = new Vector2(0f, from);
        rect.anchorMax = new Vector2(1f, to);
        rect.offsetMin = new Vector2(7f * _scale, 0f);
        rect.offsetMax = new Vector2(-4f * _scale, 0f);
    }

    private void Line(RectTransform rect, Vector2 a, Vector2 b)
    {
        Vector2 run = b - a;
        Place(rect, a, new Vector2(run.magnitude, _scale), new Vector2(0f, 0.5f));
        Quaternion angle = Quaternion.Euler(0f, 0f, Mathf.Atan2(run.y, run.x) * Mathf.Rad2Deg);
        if (rect.localRotation != angle) rect.localRotation = angle;
    }

    private static void Place(RectTransform rect, Vector2 at, Vector2 size, Vector2 pivot)
    {
        if (rect.pivot != pivot || rect.anchorMin != Vector2.zero || rect.anchorMax != Vector2.zero)
            rect.anchorMin = rect.anchorMax = Vector2.zero;
        if (rect.pivot != pivot) rect.pivot = pivot;
        if (rect.sizeDelta != size) rect.sizeDelta = size;
        if (rect.anchoredPosition != at) rect.anchoredPosition = at;
    }

    private Camera UiCamera => _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera;
    private static bool Shown(RectTransform rect) => rect != null && rect.gameObject.activeInHierarchy;

    private void AddObstacle(RectTransform rect)
    {
        if (Bounds(rect, out Rect bounds)) _obstacles.Add(bounds);
    }

    private bool BehindControls(Vector2 point)
    {
        foreach (Rect obstacle in _obstacles)
            if (obstacle.Contains(point)) return true;
        return false;
    }

    private bool Bounds(RectTransform rect, out Rect result)
    {
        result = default;
        if (!Shown(rect)) return false;
        rect.GetWorldCorners(_corners);
        Vector2 a = _root.InverseTransformPoint(_corners[0]), b = _root.InverseTransformPoint(_corners[2]);
        result = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        return result.width > 0f && result.height > 0f;
    }

    private bool Project(Camera camera, Vector3 position, out Vector2 point)
    {
        point = default;
        Vector3 screen = camera.WorldToScreenPoint(position);
        return screen.z > camera.nearClipPlane && camera.pixelRect.Contains(screen) &&
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, screen, UiCamera, out point) &&
            _root.rect.Contains(point);
    }

    private Camera WorldCamera()
    {
        var manager = SceneSingleton<CameraStateManager>.i;
        Camera camera = manager != null ? manager.mainCamera : null;
        if (Usable(camera)) return camera;
        camera = Camera.main;
        if (Usable(camera)) return camera;
        int count = Camera.allCamerasCount;
        if (_cameras.Length < count) _cameras = new Camera[count];
        if (count > 0)
            for (int i = 0, read = Camera.GetAllCameras(_cameras); i < read; i++)
                if (Usable(_cameras[i])) return _cameras[i];
        return null;
    }

    private static bool Usable(Camera camera) => camera != null && camera.isActiveAndEnabled && camera.targetTexture == null;

    private void Open(Slot source, Vector2 point)
    {
        if (HangarList.Typing || WeaponDropdownScroll.CustomOpen || WeaponDropdownScroll.HangarPopup != null ||
            source.State == PylonState.Blocked) return;
        Slot slot = _slots[source.Owner];
        if (slot.State == PylonState.Blocked || slot.Dropdown == null || !slot.Dropdown.isActiveAndEnabled ||
            !slot.Dropdown.IsInteractable()) return;
        WeaponPicker.ShowAt(slot.Dropdown, point);
    }

    private void HideBar(bool hide)
    {
        ShowBrowserDescription(WeaponPickerOptions.HideStockInfo(hide, HangarList.WeaponPicker.Value,
            HangarList.PickerStyle.Value));
        if (hide && !_liningHidden && _barLining != null)
        {
            _liningColor = _barLining.color;
            var hidden = _liningColor;
            hidden.a = 0f;
            _barLining.color = hidden;
            _liningHidden = true;
        }
        else if (!hide && _liningHidden)
        {
            if (_barLining != null) _barLining.color = _liningColor;
            _liningHidden = false;
        }
        if (hide && _barGroup == null && _bar != null)
        {
            _barGroup = _bar.GetComponent<CanvasGroup>();
            _ownBarGroup = _barGroup == null;
            if (_ownBarGroup) _barGroup = _bar.gameObject.AddComponent<CanvasGroup>();
            _barAlpha = _barGroup.alpha;
            _barRaycasts = _barGroup.blocksRaycasts;
            _barGroup.alpha = 0f;
            // The stock Show() still checks IsInteractable when a marker opens its selector.
            _barGroup.blocksRaycasts = false;
        }
        else if (!hide && _barGroup != null)
        {
            _barGroup.alpha = _barAlpha;
            _barGroup.blocksRaycasts = _barRaycasts;
            if (_ownBarGroup) Destroy(_barGroup);
            _barGroup = null;
        }
    }

    private static void SetActive(RectTransform rect, bool active)
    {
        if (rect != null && rect.gameObject.activeSelf != active) rect.gameObject.SetActive(active);
    }

    private static void SetPlate(Slot slot, bool active)
    {
        SetActive(slot.Plate, active);
        SetActive(slot.FirstLine, active);
        SetActive(slot.SecondLine, active);
    }

    private void Suspend()
    {
        CancelDrag();
        SetActive(_root, false);
        HideBar(false);
        foreach (Slot slot in _slots)
        {
            SetActive(slot.Tint, false);
            slot.NearPlaced = false;
        }
        _pointer = null;
        _hoverInfo = null;
    }

    private void Release()
    {
        Suspend();
        ReleaseBrowserDescription();
        _builder = null;
        if (_selector != null) _selector.onLoadoutChange -= Changed;
        foreach (Slot slot in _slots)
        {
            if (slot.BarPointer != null)
            {
                slot.BarPointer.View = null;
                Destroy(slot.BarPointer);
            }
            if (slot.Tint != null) Destroy(slot.Tint.gameObject);
        }
        _slots.Clear();
        _markers.Clear();
        if (_root != null) Destroy(_root.gameObject);
        _root = null;
        _receiver = null;
        _caption = null;
        _captionText = null;
    }

    private void Fail(Exception error)
    {
        if (!_loggedError) Plugin.Logger.LogWarning($"Pylon markers: using the stock weapon bar. {error.Message}");
        _loggedError = true;
        Release();
        enabled = false;
    }

    private void OnDisable() => Suspend();
    private void OnDestroy()
    {
        if (_active == this) _active = null;
        Release();
    }

    [HarmonyPatch(typeof(LoadoutSelector), nameof(LoadoutSelector.AssignAircraft))]
    private static class OnAssign
    {
        private static void Postfix(LoadoutSelector __instance) => Install(__instance);
    }
}
