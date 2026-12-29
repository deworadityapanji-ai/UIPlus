using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using NuclearOption.MissionEditorScripts.Buttons;
using TMPro;
using UIPlus.Menu;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace UIPlus.Hangar;

internal sealed partial class CompactHangarGrid : IHangarListView
{
    private sealed class Tile
    {
        internal readonly HangarAircraft Row;
        internal readonly Button Button;
        internal readonly RectTransform Rect;
        internal readonly ShowHoverText Hover;
        internal readonly MenuSnapshot Original = new();
        internal TMP_Text Label, Name, Count;
        internal Text StockLabel, Owned, Supply;
        internal Image Fill, StockBorder, StockBackground, Icon;
        internal RectTransform Separator, SelectedMark;
        internal CanvasGroup Fade;
        internal Outline Border;
        internal Button.ButtonClickedEvent FamilyClick;
        internal bool FamilyEnabled;

        internal Tile(HangarAircraft row)
        {
            Row = row;
            Rect = (RectTransform)row.Source.transform;
            Button = Rect.GetComponent<Button>();
            Hover = Rect.GetComponent<ShowHoverText>();
            Original.CaptureTree(Rect);
            StockBackground = BackgroundField?.GetValue(row.Source) as Image;
        }

        private static readonly System.Reflection.FieldInfo BackgroundField =
            HarmonyLib.AccessTools.Field(typeof(AircraftSelectionButton), "background");
    }

    private static readonly Vector2 TopLeft = new(0f, 1f), TopRight = Vector2.one, TopCenter = new(0.5f, 1f);
    private readonly HangarList _session;
    private readonly AircraftInventoryMenu _inventory;
    private readonly List<AircraftSelectionButton> _stock;
    private readonly AircraftSelectionButton[] _stockOrder;
    private readonly RectTransform _container, _parent;
    private readonly GridLayoutGroup _oldGrid;
    private readonly ContentSizeFitter _oldFitter;
    private readonly Image _oldImage;
    private readonly List<Tile> _tiles = new();
    private readonly Dictionary<HangarAircraft, Tile> _tileByRow = new();
    private readonly HashSet<HangarAircraft> _shown = new();
    private readonly Canvas _canvas;
    private readonly RectTransform _topBar;
    private readonly Color _accent;
    private readonly bool _imageWasEnabled;
    private readonly Vector2 _stockSize;
    private RectTransform _panel, _content, _viewport, _rule;
    private LayoutElement _layout;
    private ScrollRect _scroll;
    private Scrollbar _bar;
    private HangarWheel _wheel;
    private TMP_Text _count;
    private HangarSearchField _search;
    private HangarGridWatch _containerWatch;
    private IReadOnlyList<HangarAircraft> _matches;
    private bool _layoutDirty = true, _resetScroll = true;
    private float _width, _screenHeight, _contentHeight, _viewportHeight, _tileHeight;
    // Side list (CompactHangarGrid.Side.cs): a rank-grouped column docked to the left edge.
    private readonly bool _side, _byRole;
    public int Columns { get; private set; }
    public bool Visible => _panel != null && _panel.gameObject.activeInHierarchy;
    internal RectTransform PanelRect => _panel;

    internal CompactHangarGrid(HangarList session, AircraftInventoryMenu inventory, List<AircraftSelectionButton> stock,
        bool sideList = false, bool byRole = false)
    {
        _side = sideList;
        _byRole = byRole;
        _session = session;
        _inventory = inventory;
        _stock = stock;
        _stockOrder = stock.ToArray();
        _container = (RectTransform)inventory.buttonsContainer;
        _parent = (RectTransform)_container.parent;
        _topBar = inventory.transform.Find("ExpandButton") as RectTransform;
        _stockSize = _container.sizeDelta;
        _oldGrid = _container.GetComponent<GridLayoutGroup>();
        _oldFitter = _container.GetComponent<ContentSizeFitter>();
        _oldImage = _container.GetComponent<Image>();
        _imageWasEnabled = _oldImage != null && _oldImage.enabled;
        _canvas = _container.GetComponentInParent<Canvas>(true)?.rootCanvas;
        _accent = MenuSettings.ResolveAccent(MenuSettings.Accent.Value);
    }

    internal static bool IsStockGrid(AircraftInventoryMenu inventory, List<AircraftSelectionButton> stock,
        out HangarFamilies families)
    {
        families = null;
        if (inventory.buttonsContainer is not RectTransform root || stock == null || stock.Count == 0 ||
            inventory.buttonPrefab == null || inventory.buttonPrefab.GetComponent<AircraftSelectionButton>() == null ||
            root.parent != inventory.transform || (families = HangarFamilies.Read(root, stock)) == null || root.childCount != families.InGrid ||
            !root.TryGetComponent<GridLayoutGroup>(out var grid) || !grid.enabled || !StockLayout(grid) ||
            !root.TryGetComponent<ContentSizeFitter>(out var fitter) || !fitter.enabled ||
            root.GetComponent<LayoutElement>() != null) return false;

        int stockPieces = inventory.buttonPrefab.transform.childCount;
        var seen = new HashSet<AircraftSelectionButton>();
        foreach (AircraftSelectionButton tile in stock)
        {
            bool inGrid = tile != null && tile.transform.parent == root;
            if (tile == null || !seen.Add(tile) || (inGrid && (!tile.gameObject.activeSelf || tile.transform.childCount != stockPieces)) ||
                tile.definition == null || tile.definition.aircraftParameters == null ||
                !tile.TryGetComponent<Button>(out _) || !tile.TryGetComponent<ShowHoverText>(out _) ||
                tile.transform.Find("Label")?.GetComponent<Text>() == null ||
                tile.transform.Find("Icon")?.GetComponent<Image>() == null ||
                tile.transform.Find("Square")?.GetComponent<Image>() == null ||
                tile.transform.Find("Background")?.GetComponent<Image>() == null) return false;
        }
        return true;
    }

    // These are the authored AircraftButtons prefab values. A changed layout belongs to
    // the other mod (or to a game update whose inventory we have not verified).
    private static bool StockLayout(GridLayoutGroup grid) =>
        grid.cellSize == new Vector2(60f, 60f) && grid.spacing == new Vector2(5f, 5f) &&
        grid.startAxis == GridLayoutGroup.Axis.Horizontal && grid.startCorner == GridLayoutGroup.Corner.UpperLeft &&
        grid.constraint == GridLayoutGroup.Constraint.Flexible && grid.childAlignment == TextAnchor.MiddleCenter &&
        grid.padding.left == 5 && grid.padding.right == 5 && grid.padding.top == 5 && grid.padding.bottom == 5;

    internal IEnumerator Build(IEnumerable<HangarAircraft> rows)
    {
        TMP_Text font = _inventory.GetComponentInChildren<TMP_Text>(true);
        if (_canvas == null || font == null || font.font == null)
            throw new System.InvalidOperationException("the aircraft inventory canvas or font was not found");

        // Keep the original container in the inventory's vertical layout and under its expand toggle.
        // Borrow only the tiles, so the stock action row and tooltip stay where the game put them.
        long slice = Stopwatch.GetTimestamp();
        foreach (HangarAircraft row in rows)
        {
            var tile = new Tile(row);
            _tiles.Add(tile);
            _tileByRow.Add(row, tile);
            if (HangarBuildBudget.Used(slice)) { yield return null; slice = Stopwatch.GetTimestamp(); }
        }
        _oldGrid.enabled = false;
        _oldFitter.enabled = false;
        if (_oldImage != null) _oldImage.enabled = false;
        _layout = _container.gameObject.AddComponent<LayoutElement>();
        _layout.layoutPriority = 100;
        _panel = TitleMenuLayout.Paint("UI Plus compact aircraft grid", _container, TitleMenuLayout.Background);
        _panel.GetComponent<Image>().raycastTarget = true;
        if (_side)
        {
            // Positioned in screen space each frame; the stock slot collapses to nothing.
            _panel.anchorMin = _panel.anchorMax = new Vector2(0.5f, 0.5f);
            _panel.pivot = TopLeft;
        }
        else HangarUi.Stretch(_panel);
        _scroll = _panel.gameObject.AddComponent<ScrollRect>();
        _scroll.horizontal = false;
        _scroll.vertical = true;
        _scroll.movementType = ScrollRect.MovementType.Clamped;
        _scroll.scrollSensitivity = 39f;
        _scroll.inertia = false;
        _viewport = HangarUi.Rect("Aircraft viewport", _panel);
        _viewport.gameObject.AddComponent<RectMask2D>();
        _content = HangarUi.Rect("Visible aircraft", _viewport);
        _content.anchorMin = TopLeft;
        _content.anchorMax = TopRight;
        _content.pivot = TopLeft;
        _content.anchoredPosition = Vector2.zero;
        _content.sizeDelta = Vector2.zero;
        _scroll.viewport = _viewport;
        _scroll.content = _content;
        BuildScrollbar();
        _wheel = HangarWheel.Attach(_scroll, _panel);

        _search = HangarSearchField.Create(_session, _panel, font);
        var searchRect = (RectTransform)_search.transform;
        searchRect.anchorMin = TopLeft;
        searchRect.anchorMax = TopRight;
        searchRect.pivot = TopLeft;
        _count = HangarUi.Label("", _panel, font, 12f, TitleMenuLayout.Dim);
        _count.alignment = TextAlignmentOptions.MidlineRight;
        _rule = TitleMenuLayout.Paint("Header rule", _panel, new Color(1f, 1f, 1f, 0.14f));
        _rule.anchorMin = TopLeft;
        _rule.anchorMax = TopRight;
        if (_side) BuildSide(font);
        else SkinCompact();
        foreach (Tile tile in _tiles)
        {
            Style(tile, font);
            tile.Row.Source.SetHoverText();
            if (HangarBuildBudget.Used(slice)) { yield return null; slice = Stopwatch.GetTimestamp(); }
        }
        if (_side) BuildSideHeaders(font);

        _containerWatch = _container.gameObject.AddComponent<HangarGridWatch>();
        _containerWatch.Session = _session;
        _content.gameObject.AddComponent<HangarGridWatch>().Session = _session;
    }

    private void BuildScrollbar()
    {
        var track = TitleMenuLayout.Paint("Scroll track", _panel, new Color(1f, 1f, 1f, 0.12f));
        track.anchorMin = new Vector2(1f, 0f);
        track.anchorMax = TopRight;
        track.GetComponent<Image>().raycastTarget = true;
        var slide = HangarUi.Rect("Scroll area", track);
        HangarUi.Stretch(slide);
        var handle = TitleMenuLayout.Paint("Scroll handle", slide, _accent);
        handle.GetComponent<Image>().raycastTarget = true;
        HangarUi.Stretch(handle);
        _bar = track.gameObject.AddComponent<Scrollbar>();
        _bar.handleRect = handle;
        _bar.targetGraphic = handle.GetComponent<Image>();
        _bar.direction = Scrollbar.Direction.BottomToTop;
        _bar.transition = Selectable.Transition.None;
        _bar.navigation = new Navigation { mode = Navigation.Mode.None };
        _scroll.verticalScrollbar = _bar;
    }

    private void Style(Tile tile, TMP_Text font)
    {
        RectTransform rect = tile.Rect;
        rect.SetParent(_content, false);
        if (tile.Row.OpensFamily)
        {
            // The variants have rows of their own here, so this one is just its own aircraft again.
            tile.FamilyClick = tile.Button.onClick;
            tile.FamilyEnabled = tile.Row.Source.enabled;
            tile.Button.onClick = new Button.ButtonClickedEvent();
            tile.Button.onClick.AddListener(() => _session.Select(tile.Row));
            tile.Row.Source.enabled = true;
        }
        tile.Button.transition = Selectable.Transition.None;
        tile.Button.navigation = new Navigation { mode = Navigation.Mode.None };
        if (tile.Button.targetGraphic is Image hit) hit.color = new Color(0f, 0f, 0f, 0.08f);
        rect.Find("Background").GetComponent<Image>().enabled = false;
        tile.StockBorder = rect.Find("Square").GetComponent<Image>();
        tile.StockLabel = rect.Find("Label").GetComponent<Text>();
        tile.StockLabel.enabled = false;
        tile.Icon = rect.Find("Icon").GetComponent<Image>();
        tile.Icon.preserveAspect = true;
        tile.Owned = rect.Find("NumberOwned")?.GetComponent<Text>();
        tile.Supply = rect.Find("NumberSupply")?.GetComponent<Text>();
        var surface = TitleMenuLayout.Paint("Tile fill", rect, Color.clear);
        surface.SetAsFirstSibling();
        HangarUi.Stretch(surface, 1f, 1f, 1f, 1f);
        tile.Original.Own(surface.gameObject);
        tile.Fill = surface.GetComponent<Image>();
        tile.Border = surface.gameObject.AddComponent<Outline>();
        tile.Border.effectColor = _accent;
        tile.Border.effectDistance = Vector2.one * 1.3f;
        tile.Border.useGraphicAlpha = false;
        tile.Label = HangarUi.Label(tile.Row.Code, rect, font, 12f, TitleMenuLayout.Bright);
        tile.Original.Own(tile.Label.gameObject);
        if (_side)
        {
            StyleSideRow(tile, font);
            return;
        }
        // Flat tiles like the side list: hover tint, and an accent tint with a bar under the selected one.
        if (tile.Button.targetGraphic is Image flat) flat.color = Color.clear;
        tile.Fill.color = Color.white;
        tile.Border.enabled = false;
        tile.Button.targetGraphic = tile.Fill;
        tile.Button.transition = Selectable.Transition.ColorTint;
        tile.Button.colors = HoverTint;
        var mark = TitleMenuLayout.Paint("Selected", rect, new Color(_accent.r, _accent.g, _accent.b, 0.16f));
        mark.SetSiblingIndex(1);
        HangarUi.Stretch(mark);
        var underline = TitleMenuLayout.Paint("Selected bar", mark, _accent);
        underline.anchorMin = Vector2.zero;
        underline.anchorMax = new Vector2(1f, 0f);
        underline.pivot = new Vector2(0.5f, 0f);
        underline.sizeDelta = new Vector2(0f, 2f);
        tile.Original.Own(mark.gameObject);
        tile.SelectedMark = mark;
        mark.gameObject.SetActive(false);
        // Long codes (MiG-29SMT, Su-30VXN) shrink to fit the tile instead of truncating.
        tile.Label.alignment = TextAlignmentOptions.Midline;
        tile.Label.enableAutoSizing = true;
        tile.Label.overflowMode = TextOverflowModes.Overflow;
        var label = tile.Label.rectTransform;
        label.anchorMin = Vector2.zero;
        label.anchorMax = new Vector2(1f, 0f);
    }

    public bool OwnsStockGrid()
    {
        if (_inventory.buttonsContainer != _container || _stock.Count != _stockOrder.Length ||
            _container.childCount != 1 || _content == null || _content.childCount != _tiles.Count + SideChildren ||
            _oldGrid == null || _oldGrid.enabled || !StockLayout(_oldGrid) || _oldFitter == null || _oldFitter.enabled) return false;
        for (int i = 0; i < _stockOrder.Length; i++)
            if (_stock[i] == null || _stock[i] != _stockOrder[i]) return false;
        foreach (Tile tile in _tiles)
            if (tile.Rect == null || tile.Rect.parent != _content) return false;
        return true;
    }

    public void Show(IReadOnlyList<HangarAircraft> matches)
    {
        _matches = matches;
        _shown.Clear();
        foreach (HangarAircraft row in matches) _shown.Add(row);
        foreach (Tile tile in _tiles)
        {
            if (tile.Rect == null || tile.Rect.parent != _content) continue;
            bool show = _shown.Contains(tile.Row);
            if (tile.Rect.gameObject.activeSelf == show) continue;
            if (!show)
            {
                if (tile.Hover != null) tile.Hover.OnPointerExit(null);
                var events = EventSystem.current;
                if (events != null && events.currentSelectedGameObject == tile.Rect.gameObject)
                    events.SetSelectedGameObject(null);
            }
            tile.Rect.gameObject.SetActive(show);
        }
        _count.text = _side ? SideSubtitle(matches.Count) : $"{matches.Count} shown";
        _layoutDirty = _resetScroll = true;
    }

    public void Refresh(HangarAircraft row)
    {
        Tile tile = _tileByRow[row];
        if (tile.Rect == null || tile.Rect.parent != _content) return;
        if (row.OpensFamily && tile.Icon != null) tile.Icon.color = row.StockColour;
        FadeUnavailable(tile);
        if (_side)
        {
            RefreshSide(tile);
            return;
        }
        tile.StockBorder.enabled = false;
        if (tile.SelectedMark.gameObject.activeSelf != row.Selected) tile.SelectedMark.gameObject.SetActive(row.Selected);
        Color colour = row.Selected ? Color.white : row.OpensFamily ? row.StockColour : tile.StockLabel.color;
        if (!row.Selected && row.Locked && row.Available) colour.a *= 0.62f;
        tile.Label.color = colour;
    }

    // Icon, name and counts together, so aircraft this airbase cannot launch read as one faded row.
    private static void FadeUnavailable(Tile tile)
    {
        float alpha = tile.Row.Available ? 1f : tile.Row.Selected ? HangarListOptions.UnavailableSelectedAlpha
            : HangarListOptions.UnavailableAlpha;
        if (tile.Fade == null)
        {
            if (alpha == 1f || tile.Rect.TryGetComponent<CanvasGroup>(out _)) return;
            tile.Fade = tile.Rect.gameObject.AddComponent<CanvasGroup>();
        }
        if (tile.Fade.alpha != alpha) tile.Fade.alpha = alpha;
    }

    public void Tick()
    {
        if (!Visible)
        {
            if (_side) SideHidden();
            return;
        }
        if (_side)
        {
            TickSide();
            return;
        }
        float width = _topBar != null && _topBar.rect.width > 1f
            ? _topBar.rect.width * Mathf.Abs(_topBar.lossyScale.x / _container.lossyScale.x)
            : _parent.rect.width;
        float scale = Mathf.Abs(_container.lossyScale.y / _canvas.transform.lossyScale.y);
        float screenHeight = _canvas.pixelRect.height / Mathf.Max(0.01f, _canvas.scaleFactor * scale);
        if (_layoutDirty || _width != width || _screenHeight != screenHeight) Layout(width, screenHeight);
        HideStockPieces();
    }

    private void Layout(float width, float screenHeight)
    {
        _width = width;
        _screenHeight = screenHeight;
        var fit = HangarListOptions.Grid(width, screenHeight, _matches.Count);
        Columns = fit.Columns;
        _tileHeight = fit.TileHeight;
        _contentHeight = fit.ContentHeight;
        float scale = fit.Scale, inset = HangarListOptions.Inset * scale;
        float header = HangarListOptions.Header * scale, bottom = HangarListOptions.Bottom * scale;
        _viewportHeight = fit.PanelHeight - header - bottom;
        _layout.minWidth = _layout.preferredWidth = fit.PanelWidth;
        _layout.minHeight = _layout.preferredHeight = fit.PanelHeight;
        _container.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, fit.PanelWidth);
        _container.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, fit.PanelHeight);
        TitleMenu.Place(_panel, TopCenter, TopCenter, Vector2.zero, new Vector2(fit.PanelWidth, fit.PanelHeight));
        LayoutChrome(scale, fit.TileHeight + fit.Gap);
        for (int i = 0; i < _matches.Count; i++)
        {
            Tile tile = _tileByRow[_matches[i]];
            if (tile.Rect == null) continue;
            TitleMenu.Place(tile.Rect, TopLeft, TopLeft,
                new Vector2((i % Columns) * (fit.CellWidth + fit.Gap), -(i / Columns) * (fit.TileHeight + fit.Gap)),
                new Vector2(fit.CellWidth, fit.TileHeight));
            TitleMenu.Place(tile.Icon.rectTransform, TopCenter, TopCenter, new Vector2(0f, -7f * scale), Vector2.one * (22f * scale));
            PlaceBadge(tile.Owned, TopLeft, scale);
            PlaceBadge(tile.Supply, TopRight, scale);
            tile.Label.fontSizeMax = 12f * scale;
            tile.Label.fontSizeMin = 8f * scale;
            tile.Label.rectTransform.offsetMin = new Vector2(1f, 1f) * scale;
            tile.Label.rectTransform.offsetMax = new Vector2(-1f, 16f) * scale;
        }
        _layoutDirty = _resetScroll = false;
    }

    // Search header, viewport, scrollbar and scroll position, shared by both layouts.
    private void LayoutChrome(float scale, float wheelStep)
    {
        float inset = HangarListOptions.Inset * scale;
        float header = HangarListOptions.Header * scale, bottom = HangarListOptions.Bottom * scale;
        HangarUi.Stretch(_viewport, inset, bottom, inset + HangarListOptions.ScrollGutter * scale, header);
        var track = (RectTransform)_bar.transform;
        track.offsetMin = new Vector2(-inset - 7f * scale, bottom);
        track.offsetMax = new Vector2(-inset, -header);
        var search = (RectTransform)_search.transform;
        search.offsetMin = new Vector2(inset, -26f * scale);
        search.offsetMax = new Vector2(-70f * scale, -3f * scale);
        _search.SetScale(scale);
        _count.fontSize = 12f * scale;
        TitleMenu.Place(_count.rectTransform, TopRight, TopRight, new Vector2(-inset, -3f * scale),
            new Vector2(62f, 23f) * scale);
        _rule.offsetMin = new Vector2(inset, -29f * scale);
        _rule.offsetMax = new Vector2(-inset, -28f * scale);
        _content.sizeDelta = new Vector2(0f, _contentHeight);
        _wheel.Step = wheelStep;
        _bar.gameObject.SetActive(_contentHeight - _viewportHeight > 0.01f);
        _scroll.StopMovement();
        _content.anchoredPosition = new Vector2(0f, _resetScroll ? 0f : ClampScroll(_content.anchoredPosition.y));
    }

    private static void PlaceBadge(Text badge, Vector2 corner, float scale)
    {
        if (badge == null) return;
        badge.resizeTextForBestFit = false;
        badge.fontSize = Mathf.Max(1, Mathf.RoundToInt(9f * scale));
        badge.alignment = corner.x == 0f ? TextAnchor.UpperLeft : TextAnchor.UpperRight;
        TitleMenu.Place(badge.rectTransform, corner, corner, new Vector2(corner.x == 0f ? 1f : -1f, -1f) * scale,
            new Vector2(14f, 11f) * scale);
    }

    public void Focus(HangarAircraft row)
    {
        if (_side && !Searching && _folded.Remove(GroupOf(row)))
        {
            SaveFolds();
            _layoutDirty = true;
        }
        if (_side && _layoutDirty) LayoutSide(_sideScale);
        Tile tile = _tileByRow[row];
        if (tile.Button == null || !tile.Button.isActiveAndEnabled) return;
        EnsureVisible(tile);
    }

    private void EnsureVisible(Tile tile)
    {
        float top = -tile.Rect.anchoredPosition.y;
        float bottom = top + _tileHeight;
        float offset = _content.anchoredPosition.y;
        if (top < offset) offset = top;
        else if (bottom > offset + _viewportHeight) offset = bottom - _viewportHeight;
        _scroll.StopMovement();
        _content.anchoredPosition = new Vector2(0f, ClampScroll(offset));
    }

    private float ClampScroll(float y) => Mathf.Clamp(y, 0f, Mathf.Max(0f, _contentHeight - _viewportHeight));

    public void Restore()
    {
        if (_side) SideHidden();
        var events = EventSystem.current;
        if (_panel != null && events != null && events.currentSelectedGameObject != null &&
            events.currentSelectedGameObject.transform.IsChildOf(_panel))
            events.SetSelectedGameObject(null);
        if (_containerWatch != null) Object.Destroy(_containerWatch);
        // Restore in reverse so the next stock sibling is back before its predecessor.
        for (int i = _tiles.Count - 1; i >= 0; i--)
        {
            Tile tile = _tiles[i];
            if (tile.Rect == null || (tile.Rect.parent != _container && (tile.Rect.parent != _content || _content == null)))
                continue;
            tile.Original.Restore();
            if (tile.Fade != null) Object.Destroy(tile.Fade);
            if (tile.FamilyClick != null)
            {
                tile.Button.onClick = tile.FamilyClick;
                tile.Row.Source.enabled = tile.FamilyEnabled;
            }
            tile.Row.Source.SetColor();
            tile.Row.Source.SetHoverText();
        }
        if (_panel != null)
        {
            _panel.gameObject.SetActive(false);
            _panel.SetParent(null, false);
            Object.Destroy(_panel.gameObject);
        }
        if (_layout != null)
        {
            _layout.enabled = false;
            Object.Destroy(_layout);
        }
        if (_oldGrid != null) _oldGrid.enabled = true;
        if (_oldFitter != null) _oldFitter.enabled = true;
        if (_oldImage != null) _oldImage.enabled = _imageWasEnabled;
        if (_container != null) _container.sizeDelta = _stockSize;
        if (_parent != null) LayoutRebuilder.MarkLayoutForRebuild(_parent);
    }
}

internal sealed class HangarGridWatch : MonoBehaviour
{
    internal HangarList Session;
    private void OnTransformChildrenChanged() => Session?.HierarchyChanged();
}

