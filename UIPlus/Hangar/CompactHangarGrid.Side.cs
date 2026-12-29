using System.Collections.Generic;
using HarmonyLib;
using NuclearOption;
using NuclearOption.MissionEditorScripts.Buttons;
using TMPro;
using UIPlus.Menu;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace UIPlus.Hangar;

// Side list: a full-height panel docked to the left edge, between the top of the screen and the
// livery/loadout bar. Title block, underline search, flat rows with ruled rank dividers, one
// selection highlight that glides between rows, and a footer for the selected aircraft.
internal sealed partial class CompactHangarGrid
{
    private static readonly AccessTools.FieldRef<AircraftSelectionMenu, TMP_Text> AirbaseName =
        SafeFieldRef<AircraftSelectionMenu, TMP_Text>("airbaseName");

    private readonly Dictionary<int, TMP_Text> _headers = new();
    private readonly Dictionary<int, RectTransform> _headerRules = new();
    private readonly Dictionary<int, RectTransform> _headerArrows = new();
    private HashSet<int> _folded;
    private readonly Vector3[] _corners = new Vector3[4];
    private RectTransform _selection, _edge, _footerRule, _searchLine;
    private TMP_Text _title, _footerName, _footerDetail, _footerDescription;
    private ShowHoverText _descriptionHover;
    private static readonly System.Reflection.FieldInfo InventoryHover =
        AccessTools.Field(typeof(AircraftInventoryMenu), "hoverText");

    internal bool IsVisibleSide => _side && Visible;

    internal bool SetDescription(string text)
    {
        if (!_side || _footerDetail == null) return false;
        if (_footerDescription == null)
        {
            if (string.IsNullOrEmpty(text)) return true;
            _footerDescription = HangarUi.Label("", _panel, _footerDetail, 12f, TitleMenuLayout.Dim);
            _footerDescription.textWrappingMode = TMPro.TextWrappingModes.Normal;
            _footerDescription.overflowMode = TextOverflowModes.Ellipsis;
            _footerDescription.alignment = TextAlignmentOptions.TopLeft;
            if (InventoryHover?.GetValue(_inventory) is HoverText hover)
            {
                _footerDescription.raycastTarget = true;
                _descriptionHover = _footerDescription.gameObject.AddComponent<ShowHoverText>();
                _descriptionHover.SetHover(hover);
            }
        }
        text ??= "";
        if (_footerDescription.text == text) return true;
        _footerDescription.text = text;
        _descriptionHover?.SetText(text);
        _footerDescription.gameObject.SetActive(text.Length > 0);
        _layoutDirty = true;
        return true;
    }
    private Tile _selectedTile;
    private HangarBottomLayout _bottomLayout;
    private bool _lookedForBottomLayout;
    private float _sideScale, _slide, _selectionY = float.NaN;
    private RectTransform _killFeed;
    private Vector2 _killFeedHome;
    private bool _killFeedShifted;

    // Tiles plus the per-rank headers and the shared selection highlight.
    private int SideChildren => _side ? _headers.Count + 1 : 0;

    private static AccessTools.FieldRef<T, F> SafeFieldRef<T, F>(string name) where T : class
    {
        try { return AccessTools.FieldRefAccess<T, F>(name); }
        catch { return null; }
    }

    private void BuildSide(TMP_Text font)
    {
        _panel.GetComponent<Image>().color = new Color(0.02f, 0.03f, 0.04f, 0.86f);
        _edge = TitleMenuLayout.Paint("Edge", _panel, new Color(1f, 1f, 1f, 0.12f));
        _title = HangarUi.Label("AIRFRAMES", _panel, font, 22f, TitleMenuLayout.Bright);
        _title.fontStyle = FontStyles.Bold;
        _title.characterSpacing = 8f;
        _count.alignment = TextAlignmentOptions.MidlineLeft;
        _count.characterSpacing = 3f;
        _rule.GetComponent<Image>().color = _accent;

        var frame = _search.GetComponent<Image>();
        frame.color = new Color(1f, 1f, 1f, 0.035f);
        _searchLine = TitleMenuLayout.Paint("Search underline", _search.transform, new Color(1f, 1f, 1f, 0.28f));
        _searchLine.anchorMin = Vector2.zero;
        _searchLine.anchorMax = new Vector2(1f, 0f);
        _searchLine.pivot = new Vector2(0.5f, 0f);

        _selection = TitleMenuLayout.Paint("Selection", _content, new Color(_accent.r, _accent.g, _accent.b, 0.16f));
        _selection.SetAsFirstSibling();
        _selection.anchorMin = TopLeft;
        _selection.anchorMax = TopRight;
        _selection.pivot = TopLeft;
        var bar = TitleMenuLayout.Paint("Accent bar", _selection, _accent);
        bar.anchorMin = Vector2.zero;
        bar.anchorMax = new Vector2(0f, 1f);
        bar.pivot = new Vector2(0f, 0.5f);
        _selection.gameObject.SetActive(false);

        _footerRule = TitleMenuLayout.Paint("Footer rule", _panel, new Color(1f, 1f, 1f, 0.12f));
        _footerName = HangarUi.Label("", _panel, font, 16f, TitleMenuLayout.Bright);
        _footerName.fontStyle = FontStyles.Bold;
        _footerDetail = HangarUi.Label("", _panel, font, 12f, TitleMenuLayout.Dim);
        _footerDetail.characterSpacing = 1f;
    }

    private static readonly ColorBlock HoverTint = new()
    {
        normalColor = new Color(1f, 1f, 1f, 0f),
        highlightedColor = new Color(1f, 1f, 1f, 0.07f),
        pressedColor = new Color(1f, 1f, 1f, 0.12f),
        selectedColor = new Color(1f, 1f, 1f, 0f),
        disabledColor = new Color(1f, 1f, 1f, 0f),
        colorMultiplier = 1f,
        fadeDuration = 0.08f,
    };

    // The compact grid shares the side list's panel, accent rule and underline search.
    private void SkinCompact()
    {
        _panel.GetComponent<Image>().color = new Color(0.02f, 0.03f, 0.04f, 0.86f);
        _rule.GetComponent<Image>().color = new Color(_accent.r, _accent.g, _accent.b, 0.8f);
        _search.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.035f);
        _searchLine = TitleMenuLayout.Paint("Search underline", _search.transform, new Color(1f, 1f, 1f, 0.28f));
        _searchLine.anchorMin = Vector2.zero;
        _searchLine.anchorMax = new Vector2(1f, 0f);
        _searchLine.pivot = new Vector2(0.5f, 0f);
        _searchLine.sizeDelta = new Vector2(0f, 1f);
    }

    private void BuildSideHeaders(TMP_Text font)
    {
        _folded = HangarListOptions.ParseFolded(_byRole ? "" : HangarList.FoldedRankGroups.Value, _byRole);
        foreach (Tile tile in _tiles)
        {
            int rank = GroupOf(tile.Row);
            if (_headers.ContainsKey(rank)) continue;
            TMP_Text header = HangarUi.Label(_byRole ? HangarListOptions.RoleTitle((HangarRole)rank) : $"RANK {rank}",
                _content, font, 12f, TitleMenuLayout.Dim);
            header.fontStyle = FontStyles.Bold;
            header.characterSpacing = 5f;
            header.overflowMode = TextOverflowModes.Overflow;
            var line = TitleMenuLayout.Paint("Divider", header.transform, new Color(1f, 1f, 1f, 0.12f));
            var hit = TitleMenuLayout.Paint("Header hover", header.transform, Color.white);
            HangarUi.Stretch(hit);
            hit.SetAsFirstSibling();
            hit.GetComponent<Image>().raycastTarget = true;
            var button = header.gameObject.AddComponent<Button>();
            button.targetGraphic = hit.GetComponent<Image>();
            button.colors = HoverTint;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => ToggleGroup(rank));
            var arrow = HangarUi.Rect("Fold chevron", header.transform);
            for (int side = -1; side <= 1; side += 2)
            {
                var stroke = TitleMenuLayout.Paint("Stroke", arrow, TitleMenuLayout.Dim);
                TitleMenu.Place(stroke, Vector2.one * 0.5f, Vector2.one * 0.5f,
                    new Vector2(side * 2f, 0f), new Vector2(6f, 1f));
                stroke.localRotation = Quaternion.Euler(0f, 0f, side * 40f);
            }
            _headers.Add(rank, header);
            _headerRules.Add(rank, line);
            _headerArrows.Add(rank, arrow);
        }
    }

    private bool Searching => _search != null && _search.text.Length > 0;

    private void ToggleGroup(int group)
    {
        if (!_folded.Add(group)) _folded.Remove(group);
        SaveFolds();
        _layoutDirty = true;
    }

    private void SaveFolds()
    {
        if (_byRole) return; // Kept for a future release; this layout has no public setting now.
        var setting = HangarList.FoldedRankGroups;
        setting.Value = HangarListOptions.SerializeFolded(_folded, byRole: false);
        setting.ConfigFile.Save();
    }

    // Rows are grouped by required rank, or by role in the role layout.
    private int GroupOf(HangarAircraft row) => _byRole ? (int)row.Role : row.Rank;

    private void StyleSideRow(Tile tile, TMP_Text font)
    {
        // Flat rows: the stock hit area stays for clicks and hover text but draws nothing.
        if (tile.Button.targetGraphic is Image hit) hit.color = Color.clear;
        tile.Fill.color = Color.white;
        tile.Border.enabled = false;
        tile.Button.targetGraphic = tile.Fill;
        tile.Button.transition = Selectable.Transition.ColorTint;
        tile.Button.colors = HoverTint;
        tile.Label.alignment = TextAlignmentOptions.MidlineLeft;
        tile.Label.fontStyle = FontStyles.Bold;
        tile.Label.characterSpacing = 1f;
        tile.Name = HangarUi.Label(HangarListOptions.SideName(tile.Row.Name, tile.Row.Code), tile.Rect, font, 15f,
            TitleMenuLayout.Dim);
        tile.Original.Own(tile.Name.gameObject);
        tile.Count = HangarUi.Label("", tile.Rect, font, 13f, TitleMenuLayout.Dim);
        tile.Count.alignment = TextAlignmentOptions.MidlineRight;
        tile.Count.richText = true;
        tile.Original.Own(tile.Count.gameObject);
        var separator = TitleMenuLayout.Paint("Row rule", tile.Rect, new Color(1f, 1f, 1f, 0.05f));
        separator.anchorMin = Vector2.zero;
        separator.anchorMax = new Vector2(1f, 0f);
        separator.pivot = new Vector2(0.5f, 0f);
        tile.Original.Own(separator.gameObject);
        tile.Separator = separator;
        if (tile.Owned != null) tile.Owned.enabled = false;
        if (tile.Supply != null) tile.Supply.enabled = false;
    }

    private string SideSubtitle(int shown)
    {
        string airbase = null;
        var menu = _inventory.GetComponentInParent<AircraftSelectionMenu>();
        if (menu != null && AirbaseName != null)
        {
            TMP_Text label = AirbaseName(menu);
            if (label != null) airbase = label.text;
        }
        string count = Searching ? $"{shown} OF {_tiles.Count}"
            : HangarListOptions.AvailableCount(_tiles.FindAll(tile => tile.Row.Available).Count, _tiles.Count);
        return string.IsNullOrWhiteSpace(airbase) ? count : $"{airbase.Trim().ToUpperInvariant()}  ·  {count}";
    }

    private void RefreshSide(Tile tile)
    {
        HangarAircraft row = tile.Row;
        tile.StockBorder.enabled = false;
        Color code = row.Selected ? Color.white : TitleMenuLayout.Bright;
        Color name = row.Selected ? new Color(1f, 1f, 1f, 0.85f) : TitleMenuLayout.Dim;
        // Unavailable rows are faded as a whole (FadeUnavailable).
        if (!row.Selected && row.Locked && row.Available)
        {
            code.a *= 0.45f;
            name.a *= 0.45f;
        }
        // The game's own grey for these, on top of the row's fade.
        if (!row.Selected && !row.Available) code = name = Color.grey;
        tile.Label.color = code;
        tile.Name.color = name;
        string accent = ColorUtility.ToHtmlStringRGB(_accent);
        tile.Count.text = !row.Available ? "NOT HERE" : !row.MeetsRank && row.Owned == 0 ? $"RANK {row.Rank}"
            : row.Owned > 0 ? $"<color=#{accent}>{row.Owned}</color>  {row.Stock}" : row.Stock.ToString();
        tile.Count.color = !row.Selected && !row.Available ? Color.grey : row.Locked ? new Color(1f, 1f, 1f, 0.4f) : TitleMenuLayout.Dim;

        if (!_byRole) _layoutDirty = true;
        if (row.Selected)
        {
            _selectedTile = tile;
            _footerName.text = row.Name;
            _footerDetail.text = $"{Money(row.Price)}   ·   OWNED {row.Owned}   ·   FACTION {row.Stock}";
        }
        else if (_selectedTile == tile) _selectedTile = null;
    }

    private static string Money(float millions) => millions >= 1000f ? $"${millions / 1000f:0.##}b"
        : millions >= 1f ? $"${millions:0.##}m" : $"${millions * 1000f:0.#}k";

    private void TickSide()
    {
        ((RectTransform)_canvas.transform).GetWorldCorners(_corners);
        // Reference pixels are 1/1080 of the root canvas height, like the rest of the layout.
        float unit = (_corners[1].y - _corners[0].y) / 1080f;
        float scale = unit / Mathf.Max(1e-6f, Mathf.Abs(_container.lossyScale.y));
        if (_layoutDirty || Mathf.Abs(scale - _sideScale) > 1e-4f) LayoutSide(scale);

        _slide = Mathf.Min(1f, _slide + Time.unscaledDeltaTime / 0.22f);
        float ease = 1f - Mathf.Pow(1f - _slide, 3f);
        float width = HangarListOptions.SideWidth * unit;
        _panel.position = _corners[1] + new Vector3(-(1f - ease) * width, 0f, 0f);
        if (!_lookedForBottomLayout)
        {
            _lookedForBottomLayout = true;
            _bottomLayout = HangarBottomLayout.Find(_inventory, _canvas);
            if (_bottomLayout == null) Plugin.Logger.LogDebug("UI Plus: the stock hangar bottom column could not be resolved.");
        }
        _bottomLayout?.Tick(width / Mathf.Abs(_canvas.transform.lossyScale.x));
        HideStockPieces();
        MoveSelection();
        ShiftKillFeed(_corners[1].x + width);
    }

    // The stock tile re-enables its count texts (UpdateOwned) and its selection square (SetColor)
    // whenever the game refreshes it. Rows show their own counts and the shared highlight instead.
    public void Tidy() => HideStockPieces();

    // SetColor also repaints the stock background grey on every tile when the selection changes.
    // Keep it transparent (it may be the click target, so it stays enabled).
    private void HideStockPieces()
    {
        foreach (Tile tile in _tiles)
        {
            if (tile.StockBorder != null && tile.StockBorder.enabled) tile.StockBorder.enabled = false;
            if (tile.StockBackground != null && tile.StockBackground.color.a != 0f) tile.StockBackground.color = Color.clear;
            if (!_side) continue;
            if (tile.Owned != null && tile.Owned.enabled) tile.Owned.enabled = false;
            if (tile.Supply != null && tile.Supply.enabled) tile.Supply.enabled = false;
        }
    }

    private void LayoutSide(float scale)
    {
        _sideScale = scale;
        Columns = 1;
        // The stock grid slot gives its space back to the aircraft preview.
        _layout.minWidth = _layout.preferredWidth = 0f;
        _layout.minHeight = _layout.preferredHeight = 0f;
        _container.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 0f);
        _container.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 0f);

        float s = scale, panelWidth = HangarListOptions.SideWidth * s, panelHeight = HangarListOptions.SideBottom * s;
        float desc = _footerDescription != null && _footerDescription.gameObject.activeSelf ? 48f * s : 0f;
        float pad = 18f * s, top = HangarListOptions.SideListTop * s, foot = HangarListOptions.SideFooter * s + desc;
        _panel.sizeDelta = new Vector2(panelWidth, panelHeight);
        Place(_edge, new Vector2(1f, 0f), Vector2.one, new Vector2(-1f * s, 0f), new Vector2(1f * s, 0f));

        _title.fontSize = 22f * s;
        TitleMenu.Place(_title.rectTransform, TopLeft, TopLeft, new Vector2(pad, -16f * s), new Vector2(panelWidth - 2f * pad, 30f * s));
        _count.fontSize = 12f * s;
        TitleMenu.Place(_count.rectTransform, TopLeft, TopLeft, new Vector2(pad, -48f * s), new Vector2(panelWidth - 2f * pad, 18f * s));
        _rule.offsetMin = new Vector2(pad, -74f * s);
        _rule.offsetMax = new Vector2(-pad, -72f * s);
        var search = (RectTransform)_search.transform;
        search.offsetMin = new Vector2(pad, -118f * s);
        search.offsetMax = new Vector2(-pad, -86f * s);
        _search.SetScale(s * 1.08f);
        _searchLine.sizeDelta = new Vector2(0f, 1f * s);
        _searchLine.anchoredPosition = Vector2.zero;

        float inset = 8f * s, gutter = 12f * s;
        HangarUi.Stretch(_viewport, inset, foot, inset + gutter, top);
        var track = (RectTransform)_bar.transform;
        track.offsetMin = new Vector2(-inset - 4f * s, foot + 4f * s);
        track.offsetMax = new Vector2(-inset, -top);
        _viewportHeight = panelHeight - top - foot;

        _footerRule.anchorMin = Vector2.zero;
        _footerRule.anchorMax = new Vector2(1f, 0f);
        _footerRule.offsetMin = new Vector2(pad, foot - 1f * s);
        _footerRule.offsetMax = new Vector2(-pad, foot);
        _footerName.fontSize = 16f * s;
        TitleMenu.Place(_footerName.rectTransform, Vector2.zero, Vector2.zero, new Vector2(pad, 30f * s + desc), new Vector2(panelWidth - 2f * pad, 22f * s));
        _footerDetail.fontSize = 12f * s;
        TitleMenu.Place(_footerDetail.rectTransform, Vector2.zero, Vector2.zero, new Vector2(pad, 10f * s + desc), new Vector2(panelWidth - 2f * pad, 18f * s));
        if (desc > 0f)
        {
            _footerDescription.fontSize = 12f * s;
            TitleMenu.Place(_footerDescription.rectTransform, Vector2.zero, Vector2.zero, new Vector2(pad, 8f * s),
                new Vector2(panelWidth - 2f * pad, desc - 4f * s));
        }

        float rowHeight = HangarListOptions.SideRow * s, headerHeight = HangarListOptions.SideHeader * s;
        float gap = HangarListOptions.SideGap * s, width = panelWidth - 2f * inset - gutter;
        _tileHeight = rowHeight;
        foreach (TMP_Text header in _headers.Values) header.gameObject.SetActive(false);
        var groupSizes = new Dictionary<int, int>();
        var groups = new List<int>(_matches.Count);
        foreach (HangarAircraft row in _matches)
        {
            groupSizes[GroupOf(row)] = groupSizes.TryGetValue(GroupOf(row), out int n) ? n + 1 : 1;
            groups.Add(GroupOf(row));
        }
        bool searching = Searching;
        var rowsLayout = HangarListOptions.FoldLayout(groups, _folded, searching, rowHeight + gap, headerHeight, out float height);
        int rank = int.MinValue;
        int rowIndex = 0;
        Vector2 middleLeft = new(0f, 0.5f), middleRight = new(1f, 0.5f);
        foreach (HangarAircraft row in _matches)
        {
            var placement = rowsLayout[rowIndex++];
            if (GroupOf(row) != rank)
            {
                rank = GroupOf(row);
                TMP_Text header = _headers[rank];
                header.gameObject.SetActive(true);
                string title = _byRole ? HangarListOptions.RoleTitle((HangarRole)rank) : $"RANK {rank}";
                header.text = $"    {title}  ·  {groupSizes[rank]}" + (!_byRole && !row.MeetsRank ? "  ·  LOCKED" : "");
                var colour = TitleMenuLayout.Dim;
                if (!_byRole && !row.MeetsRank) colour.a = 0.5f;
                header.color = colour;
                header.fontSize = 12f * s;
                TitleMenu.Place(header.rectTransform, TopLeft, TopLeft, new Vector2(10f * s, -placement.HeaderTop - 6f * s),
                    new Vector2(width - 16f * s, headerHeight - 6f * s));
                var arrow = _headerArrows[rank];
                TitleMenu.Place(arrow, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(6f * s, 0f), new Vector2(12f, 12f) * s);
                arrow.localRotation = Quaternion.Euler(0f, 0f, !searching && _folded.Contains(rank) ? 90f : 0f);
                float text = header.GetPreferredValues(header.text).x;
                RectTransform line = _headerRules[rank];
                line.gameObject.SetActive(text + 10f * s < width - 16f * s);
                line.anchorMin = new Vector2(0f, 0.5f);
                line.anchorMax = new Vector2(1f, 0.5f);
                line.offsetMin = new Vector2(text + 10f * s, -0.5f * s);
                line.offsetMax = new Vector2(0f, 0.5f * s);
            }
            Tile tile = _tileByRow[row];
            bool visible = placement.Visible;
            SetSideRowVisible(tile, visible);
            if (!visible) continue;
            if (tile.Rect == null) continue;
            TitleMenu.Place(tile.Rect, TopLeft, TopLeft, new Vector2(0f, -placement.RowTop), new Vector2(width, rowHeight));
            HangarUi.Stretch((RectTransform)tile.Fill.transform);
            tile.Separator.offsetMin = new Vector2(10f * s, 0f);
            tile.Separator.offsetMax = new Vector2(-4f * s, 1f * s);
            TitleMenu.Place(tile.Icon.rectTransform, middleLeft, middleLeft, new Vector2(14f * s, 0f), Vector2.one * (24f * s));
            tile.Label.fontSize = 16f * s;
            TitleMenu.Place(tile.Label.rectTransform, middleLeft, middleLeft, new Vector2(48f * s, 0f), new Vector2(98f * s, rowHeight));
            float nameLeft = 148f * s, countWidth = 72f * s;
            tile.Name.fontSize = 15f * s;
            TitleMenu.Place(tile.Name.rectTransform, middleLeft, middleLeft, new Vector2(nameLeft, 0f),
                new Vector2(Mathf.Max(1f, width - nameLeft - countWidth - 6f * s), rowHeight));
            tile.Count.fontSize = 13f * s;
            TitleMenu.Place(tile.Count.rectTransform, middleRight, middleRight, new Vector2(-10f * s, 0f), new Vector2(countWidth, rowHeight));
        }
        _contentHeight = height;
        _content.sizeDelta = new Vector2(0f, _contentHeight);
        _selection.sizeDelta = new Vector2(0f, rowHeight);
        ((RectTransform)_selection.GetChild(0)).sizeDelta = new Vector2(3f * s, 0f);
        _wheel.Step = rowHeight + gap;
        _bar.gameObject.SetActive(_contentHeight - _viewportHeight > 0.01f);
        _scroll.StopMovement();
        _content.anchoredPosition = new Vector2(0f, _resetScroll ? 0f : ClampScroll(_content.anchoredPosition.y));
        _layoutDirty = _resetScroll = false;
    }

    private static void SetSideRowVisible(Tile tile, bool visible)
    {
        if (tile.Rect == null || tile.Rect.gameObject.activeSelf == visible) return;
        if (!visible)
        {
            tile.Hover?.OnPointerExit(null);
            var events = UnityEngine.EventSystems.EventSystem.current;
            if (events != null && events.currentSelectedGameObject == tile.Rect.gameObject)
                events.SetSelectedGameObject(null);
        }
        tile.Rect.gameObject.SetActive(visible);
    }

    private static void Place(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 size)
    {
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = offsetMin;
        rect.offsetMax = offsetMin + size;
    }

    // One highlight glides to the selected row instead of each row snapping its own fill.
    private void MoveSelection()
    {
        Tile tile = _selectedTile;
        bool show = tile != null && tile.Rect != null && tile.Rect.gameObject.activeSelf && tile.Rect.parent == _content;
        if (_selection.gameObject.activeSelf != show) _selection.gameObject.SetActive(show);
        if (!show)
        {
            _selectionY = float.NaN;
            return;
        }
        float target = tile.Rect.anchoredPosition.y;
        _selectionY = float.IsNaN(_selectionY) ? target
            : Mathf.Lerp(_selectionY, target, 1f - Mathf.Exp(-22f * Time.unscaledDeltaTime));
        if (Mathf.Abs(_selectionY - target) < 0.05f) _selectionY = target;
        _selection.anchoredPosition = new Vector2(0f, _selectionY);
    }

    // The multiplayer kill feed sits in the top-left corner; move it beside the panel while the list is open.
    private void ShiftKillFeed(float panelRight)
    {
        KillDisplay display = SceneSingleton<KillDisplay>.i;
        RectTransform feed = display != null ? display.transform as RectTransform : null;
        if (feed != _killFeed) UnshiftKillFeed();
        _killFeed = feed;
        if (feed == null || feed.parent == null) return;
        if (!_killFeedShifted)
        {
            feed.GetWorldCorners(_corners);
            float overlap = panelRight + 8f * Mathf.Abs(feed.lossyScale.x) - _corners[0].x;
            if (overlap <= 0f) return;
            _killFeedHome = feed.anchoredPosition;
            _killFeedShifted = true;
            feed.anchoredPosition = _killFeedHome + new Vector2(overlap / Mathf.Max(1e-6f, Mathf.Abs(feed.parent.lossyScale.x)), 0f);
        }
    }

    internal void UnshiftKillFeed()
    {
        if (_killFeedShifted && _killFeed != null) _killFeed.anchoredPosition = _killFeedHome;
        _killFeedShifted = false;
        _killFeed = null;
    }

    private void SideHidden()
    {
        RestoreBottomLayout();
        UnshiftKillFeed();
        _slide = 0f;
        _selectionY = float.NaN;
    }

    internal void RestoreBottomLayout() => _bottomLayout?.Restore();
}
