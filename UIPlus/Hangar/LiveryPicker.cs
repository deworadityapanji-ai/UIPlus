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

internal sealed class LiveryPicker : MonoBehaviour
{
    private sealed class RowHover : MonoBehaviour, IPointerEnterHandler
    {
        internal LiveryPicker Picker;
        internal int Index;
        public void OnPointerEnter(PointerEventData data) => Picker.Hover(Index);
    }

    private static readonly FieldInfo Loadout = AccessTools.Field(typeof(AircraftSelectionMenu), "loadoutSelector");
    private static readonly Vector2 TopLeft = new(0f, 1f);
    private static LiveryPicker _current;
    private static AircraftSelectionMenu _failedMenu;
    private static bool _escapeHeld;

    internal static bool IsOpen => _current != null && _current.isActiveAndEnabled;
    internal static bool Typing => IsOpen && _current._search != null && _current._search.isFocused;
    internal static bool ConsumesEscape => IsOpen || (_escapeHeld && (_escapeHeld = Input.GetKey(KeyCode.Escape)));
    internal static void Dismiss()
    {
        if (IsOpen) _current.Close();
    }

    private readonly List<int> _shown = new();
    private readonly List<(LiveryTab Tab, TMP_Text Label, RectTransform Rule)> _tabs = new();
    private readonly RectTransform[] _headers = new RectTransform[4];
    private readonly Vector3[] _corners = new Vector3[4];
    private AircraftSelectionMenu _menu;
    private Aircraft _preview;
    private StockLoadout _stock;
    private TMP_Dropdown _dropdown;
    private TMP_InputField _search;
    private RectTransform _root, _panel, _content, _cursor, _selected, _empty, _viewport;
    private ScrollRect _scroll;
    private RectTransform[] _rows;
    private WeaponStarGraphic[] _stars;
    private List<string> _keys, _labels;
    private HashSet<int> _favourites = new();
    private bool _waitingForFavourites;
    private (string Key, LiveryTab Tab)[] _entries;
    private (LiveryKey Key, TMP_Dropdown.OptionData Option)[] _source;
    private TMP_Text _font;
    private Color _accent;
    private LiveryTab _tab = LiveryTab.All;
    private float _scale, _rowHeight;
    private int _at = -1, _opened;
    private bool _closed;

    internal static bool TryOpen(TMP_Dropdown dropdown)
    {
        AircraftSelectionMenu menu = null;
        LiveryPicker picker = null;
        try
        {
            if (!HangarList.LiveryPicker.Value || dropdown == null || !dropdown.isActiveAndEnabled ||
                !dropdown.IsInteractable() || dropdown.IsExpanded || GameManager.gameState == GameState.Editor)
                return false;
            menu = dropdown.GetComponentInParent<AircraftSelectionMenu>();
            if (menu == null || !menu.isActiveAndEnabled || menu == _failedMenu ||
                !(Loadout?.GetValue(menu) is LoadoutSelector selector) || selector == null) return false;
            var stock = new StockLoadout(selector);
            if (stock.Livery != dropdown || HangarList.NewLoadoutsInstalled()) return false;
            var options = stock.Liveries;
            Canvas canvas = dropdown.GetComponentInParent<Canvas>()?.rootCanvas;
            TMP_Text font = dropdown.captionText;
            if (stock.Preview == null || options == null || options.Count == 0 || options.Count != dropdown.options.Count ||
                canvas == null || font == null || font.font == null) return false;
            foreach (var option in options)
                if (LiveryPickerOptions.Classify((int)option.Key.Type) == LiveryTab.All) return false;
            if (IsOpen && _current._dropdown == dropdown) return true;
            WeaponDropdownScroll.CloseCustomPickers();
            picker = new GameObject("UI Plus livery picker", typeof(RectTransform)).AddComponent<LiveryPicker>();
            picker._menu = menu;
            _current = picker;
            picker.Build(stock, dropdown, (RectTransform)canvas.transform, font, options);
            return true;
        }
        catch (Exception error)
        {
            Report(menu, error);
            if (picker != null) picker.Close();
            return false;
        }
    }

    private void Build(StockLoadout stock, TMP_Dropdown dropdown, RectTransform canvas, TMP_Text font,
        List<(LiveryKey Key, string Label)> options)
    {
        using var timing = new UiTiming("livery picker build", perf: true);
        _stock = stock;
        _preview = stock.Preview;
        _dropdown = dropdown;
        _font = font;
        _opened = Time.frameCount;
        _accent = MenuSettings.ResolveAccent(MenuSettings.Accent.Value);
        _root = (RectTransform)transform;
        _root.SetParent(canvas, false);
        HangarUi.Stretch(_root);
        var overlay = gameObject.AddComponent<Canvas>();
        overlay.overrideSorting = true;
        overlay.sortingOrder = 30000;
        gameObject.AddComponent<GraphicRaycaster>();
        var blocker = TitleMenuLayout.Paint("Blocker", _root, Color.clear);
        HangarUi.Stretch(blocker);
        var hit = blocker.GetComponent<Image>();
        hit.raycastTarget = true;
        hit.canvasRenderer.cullTransparentMesh = false;
        blocker.gameObject.AddComponent<Button>().onClick.AddListener(Close);

        _scale = Mathf.Max(0.01f, Mathf.Min(canvas.rect.height / 1080f,
            canvas.rect.width / (WeaponPickerOptions.Width + 16f)));
        float s = _scale, pad = 16f * s;
        _rowHeight = WeaponPickerOptions.Row * s;
        _panel = TitleMenuLayout.Paint("Livery", _root, new Color(0.02f, 0.03f, 0.04f, 0.95f));
        _panel.GetComponent<Image>().raycastTarget = true;
        _panel.anchorMin = _panel.anchorMax = _panel.pivot = Vector2.zero;
        var title = HangarUi.Label("LIVERY", _panel, _font, 18f * s, TitleMenuLayout.Bright);
        title.fontStyle = FontStyles.Bold;
        title.characterSpacing = 5f;
        TitleMenu.Place(title.rectTransform, TopLeft, TopLeft, new Vector2(pad, -12f * s), new Vector2(170f, 26f) * s);
        var hint = HangarUi.Label("ESC TO CLOSE", _panel, _font, 11f * s, TitleMenuLayout.Dim);
        hint.alignment = TextAlignmentOptions.MidlineRight;
        hint.characterSpacing = 3f;
        TitleMenu.Place(hint.rectTransform, Vector2.one, Vector2.one, new Vector2(-pad, -14f * s), new Vector2(160f, 22f) * s);
        TopRule("Title rule", _panel, pad, pad, -44f * s, 2f * s, _accent);
        _search = PickerChrome.Search(_panel, _font, "Search liveries", s, pad, _ => Guard(Filter));

        _entries = new (string, LiveryTab)[options.Count];
        _source = new (LiveryKey, TMP_Dropdown.OptionData)[options.Count];
        for (int i = 0; i < options.Count; i++)
        {
            var (key, label) = options[i];
            var option = dropdown.options[i];
            if (option == null || !string.Equals(option.text, label, StringComparison.Ordinal))
                throw new InvalidOperationException("The stock livery data no longer matches the dropdown.");
            _entries[i] = (LiveryPickerOptions.SearchKey(label ?? ""), LiveryPickerOptions.Classify((int)key.Type));
            _source[i] = (key, option);
        }
        float x = pad;
        if (!stock.TryLiveries(out _keys, out _labels)) throw new InvalidOperationException("The stock livery list is empty.");
        AddTab(LiveryTab.All, options.Count, ref x);
        AddTab(LiveryTab.Favourites, 0, ref x);
        int[] counts = LiveryPickerOptions.Counts(_entries);
        for (int i = 0; i < counts.Length; i++)
            if (counts[i] > 0) AddTab((LiveryTab)i, counts[i], ref x);

        _viewport = HangarUi.Rect("Viewport", _panel);
        HangarUi.Stretch(_viewport, 8f * s, WeaponPickerOptions.Bottom * s, 18f * s, WeaponPickerOptions.Header * s);
        _viewport.gameObject.AddComponent<RectMask2D>();
        _content = HangarUi.Rect("Liveries", _viewport);
        _content.anchorMin = _content.pivot = TopLeft;
        _content.anchorMax = Vector2.one;
        _content.sizeDelta = Vector2.zero;
        _scroll = _panel.gameObject.AddComponent<ScrollRect>();
        _scroll.horizontal = false;
        _scroll.vertical = true;
        _scroll.movementType = ScrollRect.MovementType.Clamped;
        _scroll.inertia = false;
        _scroll.viewport = _viewport;
        _scroll.content = _content;
        PickerChrome.Scrollbar(_panel, _scroll, _accent, s);
        HangarWheel.Attach(_scroll, _panel, popup: true, always: true, startAtTop: false).Step = _rowHeight;

        _selected = TitleMenuLayout.Paint("Current livery", _content, new Color(_accent.r, _accent.g, _accent.b, 0.16f));
        StretchRow(_selected, _rowHeight);
        var bar = TitleMenuLayout.Paint("Accent bar", _selected, _accent);
        bar.anchorMin = Vector2.zero;
        bar.anchorMax = Vector2.up;
        bar.pivot = new Vector2(0f, 0.5f);
        bar.sizeDelta = new Vector2(3f * s, 0f);
        _cursor = TitleMenuLayout.Paint("Cursor", _content, new Color(1f, 1f, 1f, 0.07f));
        StretchRow(_cursor, _rowHeight);
        for (int i = 0; i < _headers.Length; i++)
        {
            if (i < counts.Length && counts[i] == 0) continue;
            string label = LiveryPickerOptions.Title((LiveryTab)i);
            var header = HangarUi.Label(label, _content, _font, 11f * s, TitleMenuLayout.Dim);
            header.fontStyle = FontStyles.Bold;
            header.characterSpacing = 4f;
            StretchRow(header.rectTransform, WeaponPickerOptions.SectionHeight * s);
            header.margin = new Vector4(10f * s, 0f, 0f, 0f);
            TopRule("Section divider", header.rectTransform, header.GetPreferredValues(label).x + 20f * s, 10f * s,
                -12f * s, s, new Color(1f, 1f, 1f, 0.14f));
            _headers[i] = header.rectTransform;
        }
        _rows = new RectTransform[options.Count];
        _stars = new WeaponStarGraphic[options.Count];
        for (int i = 0; i < _rows.Length; i++) BuildRow(i, options[i].Label);
        _empty = HangarUi.Label("No liveries match", _viewport, _font, 15f * s, TitleMenuLayout.Dim).rectTransform;
        StretchRow(_empty, _rowHeight);
        _empty.GetComponent<TMP_Text>().alignment = TextAlignmentOptions.Midline;
        LoadFavourites();
        Filter();
        FocusSearch();
    }

    private static void TopRule(string name, Transform parent, float left, float right, float depth, float height, Color colour)
    {
        var line = TitleMenuLayout.Paint(name, parent, colour);
        line.anchorMin = TopLeft;
        line.anchorMax = Vector2.one;
        line.offsetMin = new Vector2(left, depth);
        line.offsetMax = new Vector2(-right, depth + height);
    }

    private static void StretchRow(RectTransform rect, float height)
    {
        rect.anchorMin = rect.pivot = TopLeft;
        rect.anchorMax = Vector2.one;
        rect.sizeDelta = new Vector2(0f, height);
        rect.anchoredPosition = Vector2.zero;
    }

    private static Button Button(RectTransform rect, Graphic target, Action clicked)
    {
        target.raycastTarget = true;
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = target;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(() => clicked());
        return button;
    }

    private void AddTab(LiveryTab tab, int count, ref float x)
    {
        string caption = count > 0 ? $"{LiveryPickerOptions.Title(tab)}  {count}" : LiveryPickerOptions.Title(tab);
        float s = _scale;
        var label = HangarUi.Label(caption, _panel, _font, 12f * s, TitleMenuLayout.Dim);
        label.alignment = TextAlignmentOptions.Midline;
        label.fontStyle = FontStyles.Bold;
        label.characterSpacing = 2f;
        float width = label.GetPreferredValues(caption).x + 18f * s;
        TitleMenu.Place(label.rectTransform, TopLeft, TopLeft, new Vector2(x, -96f * s), new Vector2(width, 26f * s));
        var rule = TitleMenuLayout.Paint("Tab rule", label.transform, _accent);
        rule.anchorMin = Vector2.zero;
        rule.anchorMax = Vector2.right;
        rule.pivot = new Vector2(0.5f, 0f);
        rule.sizeDelta = new Vector2(-12f * s, 2f * s);
        Button(label.rectTransform, label, () => Guard(() => SetTab(tab)));
        _tabs.Add((tab, label, rule));
        x += width + 2f * s;
    }

    private void BuildRow(int index, string caption)
    {
        float s = _scale;
        var row = _rows[index] = TitleMenuLayout.Paint("Livery row", _content, Color.white);
        StretchRow(row, _rowHeight);
        var hit = row.GetComponent<Image>();
        hit.canvasRenderer.cullTransparentMesh = false;
        var button = Button(row, hit, () => Guard(() => Apply(index)));
        button.transition = Selectable.Transition.ColorTint;
        button.colors = new ColorBlock
        {
            normalColor = Color.clear, highlightedColor = new Color(1f, 1f, 1f, 0.07f),
            pressedColor = new Color(1f, 1f, 1f, 0.12f), selectedColor = Color.clear,
            disabledColor = Color.clear, colorMultiplier = 1f, fadeDuration = 0.08f,
        };
        var label = HangarUi.Label(caption ?? "", row, _font, 15f * s, TitleMenuLayout.Bright);
        label.richText = false;
        HangarUi.Stretch(label.rectTransform, 12f * s, 0f, 38f * s, 0f);
        BuildStar(index, row);
        var hover = row.gameObject.AddComponent<RowHover>();
        hover.Picker = this;
        hover.Index = index;
        TopRule("Row rule", row, 10f * s, 4f * s, -_rowHeight, s, new Color(1f, 1f, 1f, 0.05f));
    }

    private void BuildStar(int index, RectTransform row)
    {
        float s = _scale;
        var frame = TitleMenuLayout.Paint("Favourite", row, Color.clear);
        var hit = frame.GetComponent<Image>();
        hit.canvasRenderer.cullTransparentMesh = false;
        var right = new Vector2(1f, 0.5f);
        TitleMenu.Place(frame, right, right, new Vector2(-4f * s, 0f), new Vector2(30f, 34f) * s);
        Button(frame, hit, () => Guard(() => ToggleFavourite(index)));
        var star = HangarUi.Rect("Star", frame);
        TitleMenu.Place(star, Vector2.one * 0.5f, Vector2.one * 0.5f, Vector2.zero, Vector2.one * (16f * s));
        _stars[index] = star.gameObject.AddComponent<WeaponStarGraphic>();
        _stars[index].color = _accent;
        _stars[index].raycastTarget = false;
    }

    private void LoadFavourites()
    {
        _waitingForFavourites = !PresetStore.TryGet(out PresetFile file);
        if (_waitingForFavourites) return;
        file.Aircraft.TryGetValue(_stock.AircraftKey, out AircraftPresets group);
        _favourites = LoadoutPresets.FavouriteLiveries(group?.Liveries, _keys, _labels);
    }

    private void ToggleFavourite(int index)
    {
        if (!StockIsActive) { Close(); return; }
        string aircraft = _stock.AircraftKey;
        if (PresetStore.Edit(file => LoadoutPresets.ToggleLivery(PresetStore.For(file, aircraft), index, _keys, _labels)))
        {
            // Keep the list still under the pointer; only the starred row moves to or from the top.
            Vector2 offset = _content.anchoredPosition;
            LoadFavourites();
            Filter();
            _content.anchoredPosition = new Vector2(0f, Mathf.Clamp(offset.y, 0f,
                Mathf.Max(0f, _content.sizeDelta.y - _viewport.rect.height)));
        }
        FocusSearch();
    }

    private void SetTab(LiveryTab tab)
    {
        _tab = tab;
        Filter();
        FocusSearch();
    }

    private void Filter()
    {
        LiveryPickerOptions.Filter(_entries, _tab, LiveryPickerOptions.SearchKey(_search.text), _shown, _favourites);
        foreach (RectTransform row in _rows) row.gameObject.SetActive(false);
        foreach (RectTransform header in _headers)
            if (header != null) header.gameObject.SetActive(false);
        int sections = 0;
        float y = 0f;
        LiveryTab previous = LiveryTab.All;
        foreach (int index in _shown)
        {
            LiveryTab tab = _favourites.Contains(index) ? LiveryTab.Favourites : _entries[index].Tab;
            if (_tab == LiveryTab.All && tab != previous)
            {
                PlaceRow(_headers[(int)tab], y);
                y += WeaponPickerOptions.SectionHeight * _scale;
                sections++;
            }
            PlaceRow(_rows[index], y);
            y += _rowHeight;
            previous = tab;
        }
        _content.sizeDelta = new Vector2(0f, y);
        _scroll.StopMovement();
        _content.anchoredPosition = Vector2.zero;
        _empty.gameObject.SetActive(_shown.Count == 0);
        _empty.GetComponent<TMP_Text>().text = _tab == LiveryTab.Favourites && _favourites.Count == 0
            ? "Click a livery's star to add it here" : "No liveries match";
        foreach (var (tab, label, rule) in _tabs)
        {
            label.color = tab == _tab ? TitleMenuLayout.Bright : TitleMenuLayout.Dim;
            rule.gameObject.SetActive(tab == _tab);
        }
        int current = _shown.IndexOf(_dropdown.value);
        _selected.gameObject.SetActive(current >= 0);
        if (current >= 0) _selected.anchoredPosition = _rows[_dropdown.value].anchoredPosition;
        _at = _shown.Count == 0 ? -1 : _search.text.Length == 0 && current >= 0 ? current : 0;
        PlacePanel(sections);
        ShowCursor(scroll: true);
    }

    private static void PlaceRow(RectTransform row, float down)
    {
        row.anchoredPosition = new Vector2(0f, -down);
        row.gameObject.SetActive(true);
    }

    private void PlacePanel(int sections)
    {
        float margin = 8f * _scale;
        Rect area = _root.rect;
        Vector2 size = new(Mathf.Min(WeaponPickerOptions.Width * _scale, Mathf.Max(1f, area.width - 2f * margin)),
            Mathf.Min(WeaponPickerOptions.PanelHeight(_shown.Count, _scale, sections), Mathf.Max(1f, area.height - 2f * margin)));
        _panel.sizeDelta = size;
        var box = _dropdown.transform.parent as RectTransform ?? (RectTransform)_dropdown.transform;
        box.GetWorldCorners(_corners);
        Vector2 topLeft = (Vector2)_root.InverseTransformPoint(_corners[1]) - area.min;
        _panel.anchoredPosition = new Vector2(
            Mathf.Clamp(topLeft.x, margin, Mathf.Max(margin, area.width - size.x - margin)),
            Mathf.Clamp(topLeft.y + 6f * _scale, margin, Mathf.Max(margin, area.height - size.y - margin)));
    }

    private void Hover(int index)
    {
        if (_closed) return;
        try
        {
            _at = _shown.IndexOf(index);
            ShowCursor(scroll: false);
        }
        catch (Exception error) { Fail(error); }
    }

    private void ShowCursor(bool scroll)
    {
        int index = LiveryPickerOptions.StockIndex(_shown, _at);
        _cursor.gameObject.SetActive(index >= 0);
        foreach (int row in _shown)
        {
            bool favourite = _favourites.Contains(row);
            _stars[row].Filled = favourite;
            _stars[row].enabled = favourite || row == index;
        }
        if (index < 0) return;
        _cursor.anchoredPosition = _rows[index].anchoredPosition;
        if (!scroll) return;
        float top = -_cursor.anchoredPosition.y, height = _viewport.rect.height;
        float offset = _content.anchoredPosition.y;
        if (top < offset) offset = top;
        else if (top + _rowHeight > offset + height) offset = top + _rowHeight - height;
        _content.anchoredPosition = new Vector2(0f, Mathf.Clamp(offset, 0f, Mathf.Max(0f, _content.sizeDelta.y - height)));
    }

    private void FocusSearch()
    {
        var events = EventSystem.current;
        if (events != null && events.currentSelectedGameObject != _search.gameObject)
            events.SetSelectedGameObject(_search.gameObject);
        if (!_search.isFocused) _search.ActivateInputField();
    }

    private bool StockIsActive => _menu != null && _menu.isActiveAndEnabled && _dropdown != null &&
        _dropdown.isActiveAndEnabled && _dropdown.IsInteractable() && _preview != null && _stock.Preview == _preview;

    private void LateUpdate()
    {
        try
        {
            if (!StockIsActive || !HangarList.LiveryPicker.Value) { Close(); return; }
            if (_opened == Time.frameCount) return;
            if (_waitingForFavourites && PresetStore.TryGet(out _)) { LoadFavourites(); Filter(); }
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                _escapeHeld = true;
                Close();
                return;
            }
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            {
                Apply(LiveryPickerOptions.StockIndex(_shown, _at));
                return;
            }
            if (Input.GetKeyDown(KeyCode.Tab))
            {
                int at = _tabs.FindIndex(item => item.Tab == _tab);
                bool back = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
                SetTab(_tabs[(at + (back ? _tabs.Count - 1 : 1)) % _tabs.Count].Tab);
                return;
            }
            int step = Input.GetKeyDown(KeyCode.DownArrow) ? 1 : Input.GetKeyDown(KeyCode.UpArrow) ? -1 :
                Input.GetKeyDown(KeyCode.PageDown) ? 8 : Input.GetKeyDown(KeyCode.PageUp) ? -8 : 0;
            bool home = Input.GetKeyDown(KeyCode.Home), end = Input.GetKeyDown(KeyCode.End);
            if (step == 0 && !home && !end) return;
            _at = LiveryPickerOptions.Move(_at, _shown.Count, step, home, end);
            ShowCursor(scroll: true);
        }
        catch (Exception error) { Fail(error); }
    }

    private void Apply(int index)
    {
        if (index < 0 || !_shown.Contains(index)) { FocusSearch(); return; }
        if (!StockIsActive) { Close(); return; }
        var options = _stock.Liveries;
        if (options == null || options.Count != _source.Length || _dropdown.options.Count != _source.Length ||
            !options[index].Key.Equals(_source[index].Key) || !ReferenceEquals(_dropdown.options[index], _source[index].Option))
            throw new InvalidOperationException("The stock livery list changed while it was open.");
        TMP_Dropdown dropdown = _dropdown;
        Close();
        if (dropdown.value != index) dropdown.value = index;
    }

    private void Guard(Action action)
    {
        if (_closed) return;
        try { action(); }
        catch (Exception error) { Fail(error); }
    }

    private void Fail(Exception error)
    {
        Report(_menu, error);
        Close();
    }

    private static void Report(AircraftSelectionMenu menu, Exception error)
    {
        if (menu != null && _failedMenu == menu) return;
        _failedMenu = menu;
        Plugin.Logger.LogWarning($"Livery picker: using the stock dropdown. {error.Message}");
    }

    private void Close()
    {
        if (_closed) return;
        _closed = true;
        if (_current == this) _current = null;
        try
        {
            var events = EventSystem.current;
            if (_search != null && events != null && !events.alreadySelecting && events.currentSelectedGameObject == _search.gameObject)
                events.SetSelectedGameObject(null);
        }
        catch (Exception error) { Report(_menu, error); }
        finally
        {
            gameObject.SetActive(false);
            Destroy(gameObject);
        }
    }

    private void OnDestroy()
    {
        if (_current == this) _current = null;
    }
}
