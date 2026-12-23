using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TMPro;
using UIPlus.Menu;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace UIPlus.Hangar;

// Replaces the stock weapon dropdown's long list with a searchable, categorised panel. Choosing a
// weapon sets the stock dropdown's value, so the game's own selection, symmetry and cost logic run.
internal sealed partial class WeaponPicker : MonoBehaviour
{
    private sealed class Option
    {
        internal int Index;
        internal WeaponMount Mount;
        internal string Label, Key, MountKey, Detail;
        internal bool Favourite, Standard;
        internal WeaponCategory? Category;
        internal RectTransform Row;
        internal Image Fill;
        internal TMP_Text Name, Info;
        internal WeaponStarGraphic Star;
        internal Image Icon;
        internal Color IconRest;
        internal Sprite IconSource;
        internal bool IconPending;
    }

    private sealed class RowEvents : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        internal WeaponPicker Picker;
        internal Option Option;
        public void OnPointerEnter(PointerEventData eventData) => Picker.HoverRow(Option, fromMouse: true);
        public void OnPointerExit(PointerEventData eventData) => Picker.LeaveBrowserCard(Option);
    }

    private static readonly FieldInfo Hardpoint = AccessTools.Field(typeof(WeaponSelector), "hardpointName");
    private static readonly FieldInfo HoverEvent = AccessTools.Field(typeof(WeaponSelector), "OnHover");
    private static bool _escapeHeld;
    private static TMP_Dropdown _anchorDropdown;
    private static Vector2 _anchorPoint;

    internal static WeaponPicker Current { get; private set; }
    internal static bool IsOpen => Current != null;
    internal static WeaponSelector EditingSelector => Current != null ? Current._selector : null;
    internal static void NotifyHover(WeaponSelector selector, WeaponMount mount)
    {
        if (selector != null) (HoverEvent?.GetValue(selector) as Action<WeaponMount>)?.Invoke(mount);
    }
    internal static bool Typing => Current != null && Current._search != null && Current._search.isFocused;
    internal static bool ConsumesEscape => IsOpen || (_escapeHeld && (_escapeHeld = Input.GetKey(KeyCode.Escape)));

    private readonly List<Option> _options = new();
    private readonly List<Option> _shown = new();
    private readonly List<(TMP_Text Label, RectTransform Line, int Tab)> _tabs = new();
    private readonly Dictionary<WeaponSection, RectTransform> _headers = new();
    private TMP_Dropdown _dropdown;
    private WeaponSelector _selector;
    private RectTransform _root, _panel, _content, _cursor, _selected;
    private ScrollRect _scroll;
    private TMP_InputField _search;
    private TMP_Text _font;
    private Color _accent, _iconColor = Color.white;
    private Material _iconMaterial;
    private static readonly FieldInfo InfoImage = AccessTools.Field(typeof(AircraftSelectionMenu), "weaponImage");
    private int _tab = -1, _cursorIndex = -1, _opened;
    private int _sectionCount;
    private float _scale, _rowHeight;
    private bool _waitingForFavourites;
    private Vector2? _calloutAnchor;
    private Camera _uiCamera;
    private readonly Vector3[] _slotCorners = new Vector3[4];

    internal static void ShowAt(TMP_Dropdown dropdown, Vector2 screenPoint)
    {
        _anchorDropdown = dropdown;
        _anchorPoint = screenPoint;
        try { dropdown.Show(); }
        finally { _anchorDropdown = null; }
    }

    // Called from TMP_Dropdown.Show. Returns true when the picker took over this dropdown.
    internal static bool TryOpen(TMP_Dropdown dropdown)
    {
        try
        {
            if (!HangarList.WeaponPicker.Value || dropdown == null ||
                GameManager.gameState == GameState.Editor || HangarList.NewLoadoutsInstalled()) return false;
            var selector = dropdown.GetComponentInParent<WeaponSelector>();
            if (!StockLoadout.TryOptions(selector, dropdown, out var options))
                return false;
            WeaponDropdownScroll.CloseCustomPickers();
            Canvas root = dropdown.GetComponentInParent<Canvas>()?.rootCanvas;
            TMP_Text font = dropdown.captionText != null ? dropdown.captionText : dropdown.GetComponentInChildren<TMP_Text>(true);
            if (root == null || font == null || font.font == null) return false;
            var host = new GameObject("UI Plus weapon picker", typeof(RectTransform));
            var picker = host.AddComponent<WeaponPicker>();
            Current = picker;
            picker.Build(dropdown, selector, options, (RectTransform)root.transform, font);
            return true;
        }
        catch (Exception error)
        {
            Plugin.Logger.LogWarning($"Weapon picker: using the stock list because {error.Message}");
            if (Current != null) Current.Close(apply: -1);
            return false;
        }
    }

    private void Build(TMP_Dropdown dropdown, WeaponSelector selector, List<(int Index, WeaponMount Mount)> options,
        RectTransform root, TMP_Text font)
    {
        using var timing = new UiTiming("weapon picker build", perf: true);
        _dropdown = dropdown;
        _selector = selector;
        if (_anchorDropdown == dropdown) _calloutAnchor = _anchorPoint;
        var rootCanvas = root.GetComponent<Canvas>();
        _uiCamera = rootCanvas != null && rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? rootCanvas.worldCamera : null;
        _font = font;
        _accent = MenuSettings.ResolveAccent(MenuSettings.Accent.Value);
        _opened = Time.frameCount;
        _root = (RectTransform)transform;
        _root.SetParent(root, false);
        HangarUi.Stretch(_root);
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.overrideSorting = true;
        canvas.sortingOrder = 30000;
        gameObject.AddComponent<GraphicRaycaster>();
        _scale = Mathf.Max(0.01f, root.rect.height / 1080f);
        _browser = HangarList.PickerStyle.Value == WeaponPickerStyle.FullBrowser;

        // Clicking anywhere outside the panel closes it, like the stock dropdown's blocker.
        var blocker = TitleMenuLayout.Paint("Blocker", _root, Color.clear);
        HangarUi.Stretch(blocker);
        blocker.GetComponent<Image>().raycastTarget = true;
        blocker.gameObject.AddComponent<Button>().onClick.AddListener(() => Close(apply: -1));

        HashSet<string> standard;
        using (new UiTiming("weapon picker standard mounts", perf: true))
            standard = StockLoadout.StandardWeapons(selector);
        foreach (var (i, mount) in options)
        {
            string label = dropdown.options[i].text ?? "";
            string mountKey = StockLoadout.MountKey(mount);
            _options.Add(new Option
            {
                Index = i, Mount = mount, Label = mount == null ? "Empty" : label,
                Key = HangarListOptions.SearchKey(label), Category = mount == null ? null : CategoryOf(mount),
                Detail = mount == null ? "" : Detail(mount), MountKey = mountKey, Standard = standard.Contains(mountKey),
            });
        }

        // Draw icons the way the game's own weapon info box does (its material and tint), which keeps
        // the sprites' dark backing out of view and matches the green line art.
        var menu = selector.GetComponentInParent<AircraftSelectionMenu>();
        if (menu != null && InfoImage?.GetValue(menu) is Image info)
        {
            _iconMaterial = info.material;
            _iconColor = info.color;
        }
        BuildPanel();
        Filter();
        Place();
        _search.ActivateInputField();
        EventSystem.current?.SetSelectedGameObject(_search.gameObject);
    }

    private static WeaponCategory CategoryOf(WeaponMount mount)
    {
        WeaponInfo info = mount.info;
        return WeaponPickerOptions.Category(info != null, info != null && info.missile, info != null && info.bomb,
            info != null && info.glideBomb, info != null && info.gun, info != null && info.energy, mount.GunAmmo,
            info != null ? info.effectiveness.antiAir : 0f, info != null ? info.effectiveness.antiSurface : 0f);
    }

    private static string Detail(WeaponMount mount)
    {
        var parts = new List<string>();
        WeaponInfo info = mount.info;
        try
        {
            if (info != null && !info.cargo && !info.troops)
            {
                string seeker = info.weaponPrefab != null ? info.weaponPrefab.GetComponent<MissileSeeker>()?.GetSeekerType()
                    : info.energy ? "Laser" : info.gun ? "Gun" : null;
                if (!string.IsNullOrEmpty(seeker)) parts.Add(seeker);
                if (info.targetRequirements.maxRange > 0f) parts.Add(UnitConverter.DistanceReading(info.targetRequirements.maxRange));
                if (info.nuclear) parts.Add("Nuclear");
            }
        }
        catch { /* modded weapons without the stock components still get a mass readout */ }
        if (mount.mass > 0f) parts.Add(UnitConverter.WeightReading(mount.mass));
        return string.Join("  ·  ", parts);
    }

    private void BuildPanel()
    {
        _panel = TitleMenuLayout.Paint("Panel", _root, new Color(0.02f, 0.03f, 0.04f, _browser ? 0.92f : 0.95f));
        _panel.GetComponent<Image>().raycastTarget = true;
        _panel.anchorMin = _panel.anchorMax = Vector2.zero;
        _panel.pivot = Vector2.zero;
        if (_browser) PlaceBrowser();
        float s = _scale, pad = 16f * s;

        string slot = (Hardpoint?.GetValue(_selector) as TMP_Text)?.text ?? "Weapon";
        var title = HangarUi.Label(slot.ToUpperInvariant(), _panel, _font, 18f * s, TitleMenuLayout.Bright);
        title.fontStyle = FontStyles.Bold;
        title.characterSpacing = 5f;
        title.rectTransform.anchorMin = new Vector2(0f, 1f);
        title.rectTransform.anchorMax = Vector2.one;
        title.rectTransform.pivot = new Vector2(0f, 1f);
        title.rectTransform.offsetMin = new Vector2(pad, -38f * s);
        title.rectTransform.offsetMax = new Vector2(-pad - 170f * s, -12f * s);
        var hint = HangarUi.Label("ESC TO CLOSE", _panel, _font, 11f * s, TitleMenuLayout.Dim);
        hint.alignment = TextAlignmentOptions.MidlineRight;
        hint.characterSpacing = 3f;
        TitleMenu.Place(hint.rectTransform, Vector2.one, Vector2.one, new Vector2(-pad, -14f * s), new Vector2(160f * s, 22f * s));
        var rule = TitleMenuLayout.Paint("Rule", _panel, _accent);
        rule.anchorMin = new Vector2(0f, 1f);
        rule.anchorMax = Vector2.one;
        rule.offsetMin = new Vector2(pad, -44f * s);
        rule.offsetMax = new Vector2(-pad, -42f * s);

        RectTransform results = _browser ? BuildBrowserColumns() : _panel;
        _search = PickerChrome.Search(_browser ? _categories : _panel, _font, "Search weapons", s, pad, _ => Filter());

        // Tabs: All plus each category this slot actually offers, with counts.
        var counts = new int[Enum.GetValues(typeof(WeaponCategory)).Length];
        foreach (Option option in _options) if (option.Category.HasValue) counts[(int)option.Category.Value]++;
        float x = pad;
        AddTab(_browser ? $"ALL  {_options.Count}" : "ALL", -1, ref x, s);
        for (int c = 0; c < counts.Length; c++)
            if (counts[c] > 0) AddTab($"{WeaponPickerOptions.Title((WeaponCategory)c)}  {counts[c]}", c, ref x, s);

        float top = _browser ? 0f : WeaponPickerOptions.Header;
        var viewport = HangarUi.Rect("Viewport", results);
        HangarUi.Stretch(viewport, 8f * s, WeaponPickerOptions.Bottom * s, 18f * s, top * s);
        viewport.gameObject.AddComponent<RectMask2D>();
        _content = HangarUi.Rect("Weapons", viewport);
        _content.anchorMin = new Vector2(0f, 1f);
        _content.anchorMax = Vector2.one;
        _content.pivot = new Vector2(0f, 1f);
        _content.sizeDelta = Vector2.zero;
        _scroll = results.gameObject.AddComponent<ScrollRect>();
        _scroll.horizontal = false;
        _scroll.movementType = ScrollRect.MovementType.Clamped;
        _scroll.inertia = false;
        _scroll.viewport = viewport;
        _scroll.content = _content;
        PickerChrome.Scrollbar(results, _scroll, _accent, s, top);
        _rowHeight = (_browser ? 112f : WeaponPickerOptions.Row) * s;
        HangarWheel.Attach(_scroll, results, popup: true, always: _browser, startAtTop: !_browser).Step = _rowHeight;

        _selected = TitleMenuLayout.Paint("Current", _content, new Color(_accent.r, _accent.g, _accent.b, 0.16f));
        var bar = TitleMenuLayout.Paint("Accent bar", _selected, _accent);
        bar.anchorMin = Vector2.zero;
        bar.anchorMax = new Vector2(0f, 1f);
        bar.pivot = new Vector2(0f, 0.5f);
        bar.sizeDelta = new Vector2(3f * s, 0f);
        _cursor = TitleMenuLayout.Paint("Cursor", _content, new Color(1f, 1f, 1f, 0.07f));
        foreach (RectTransform mark in new[] { _selected, _cursor })
        {
            mark.anchorMin = new Vector2(0f, 1f);
            mark.anchorMax = _browser ? TopLeft : Vector2.one;
            mark.pivot = new Vector2(0f, 1f);
            mark.sizeDelta = new Vector2(_cardWidth, _rowHeight);
        }

        AddHeader(WeaponSection.Favourites, "FAVOURITES", s);
        AddHeader(WeaponSection.Standard, "STANDARD", s);
        AddHeader(WeaponSection.All, "ALL WEAPONS", s);
        foreach (Option option in _options) BuildRow(option, s);
    }

    private static readonly Vector2 TopLeft = new(0f, 1f);

    private void AddTab(string text, int tab, ref float x, float s)
    {
        var label = HangarUi.Label(text, _browser ? _categories : _panel, _font, 12f * s, TitleMenuLayout.Dim);
        label.fontStyle = FontStyles.Bold;
        label.characterSpacing = 2f;
        label.alignment = TextAlignmentOptions.Midline;
        label.overflowMode = TextOverflowModes.Overflow;
        label.raycastTarget = true;
        float width = _browser ? _categoryWidth - 32f * s : label.GetPreferredValues(text).x + 18f * s;
        if (_browser)
        {
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.overflowMode = TextOverflowModes.Ellipsis;
            TitleMenu.Place(label.rectTransform, TopLeft, TopLeft, new Vector2(16f * s, -x - 84f * s),
                new Vector2(width, 33f * s));
        }
        else TitleMenu.Place(label.rectTransform, TopLeft, TopLeft, new Vector2(x, -96f * s), new Vector2(width, 26f * s));
        var line = TitleMenuLayout.Paint("Tab line", label.transform, _accent);
        line.anchorMin = Vector2.zero;
        line.anchorMax = new Vector2(1f, 0f);
        line.pivot = new Vector2(0.5f, 0f);
        line.sizeDelta = new Vector2(-12f * s, 2f * s);
        var button = label.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(() => SetTab(tab));
        _tabs.Add((label, line, tab));
        x += _browser ? 36f * s : width + 2f * s;
    }

    private void BuildRow(Option option, float s)
    {
        var row = TitleMenuLayout.Paint(option.Label, _content, Color.white);
        option.Row = row;
        row.anchorMin = new Vector2(0f, 1f);
        row.anchorMax = _browser ? TopLeft : Vector2.one;
        row.pivot = new Vector2(0f, 1f);
        row.sizeDelta = new Vector2(_cardWidth, _rowHeight);
        option.Fill = row.GetComponent<Image>();
        option.Fill.raycastTarget = true;
        var button = row.gameObject.AddComponent<Button>();
        button.targetGraphic = option.Fill;
        button.transition = Selectable.Transition.ColorTint;
        button.colors = new ColorBlock
        {
            normalColor = new Color(1f, 1f, 1f, _browser ? 0.035f : 0f),
            highlightedColor = new Color(1f, 1f, 1f, _browser ? 0.07f : 0f),
            pressedColor = new Color(1f, 1f, 1f, 0.12f), selectedColor = new Color(1f, 1f, 1f, 0f),
            disabledColor = new Color(1f, 1f, 1f, 0f), colorMultiplier = 1f, fadeDuration = 0.05f,
        };
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(() => Close(option.Index));
        var events = row.gameObject.AddComponent<RowEvents>();
        events.Picker = this;
        events.Option = option;

        Sprite icon = option.Mount?.info != null ? option.Mount.info.weaponIcon : null;
        if (icon != null)
        {
            var image = option.Icon = HangarUi.Rect("Icon", row).gameObject.AddComponent<Image>();
            option.IconSource = icon;
            option.IconPending = !WeaponIcons.TryCached(icon, out Sprite art);
            image.preserveAspect = true;
            SetIcon(option, art, option.Index == _dropdown.value);
            image.raycastTarget = false;
            TitleMenu.Place(image.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f * s, 0f),
                new Vector2(91f * s, 32f * s));
        }
        option.Name = HangarUi.Label(option.Label, row, _font, 15f * s, option.Mount == null ? TitleMenuLayout.Dim : TitleMenuLayout.Bright);
        option.Name.rectTransform.anchorMin = new Vector2(0f, 0f);
        option.Name.rectTransform.anchorMax = new Vector2(0.62f, 1f);
        option.Name.rectTransform.offsetMin = new Vector2(112f * s, 0f);
        option.Name.rectTransform.offsetMax = Vector2.zero;
        option.Info = HangarUi.Label(option.Detail, row, _font, 12f * s, TitleMenuLayout.Dim);
        option.Info.alignment = TextAlignmentOptions.MidlineRight;
        option.Info.rectTransform.anchorMin = new Vector2(0.62f, 0f);
        option.Info.rectTransform.anchorMax = Vector2.one;
        option.Info.rectTransform.offsetMin = new Vector2(8f * s, 0f);
        option.Info.rectTransform.offsetMax = new Vector2(-38f * s, 0f);
        if (!_browser)
        {
            Fit(option.Name, 0.70f);
            Fit(option.Info, 0.76f);
        }
        if (!string.IsNullOrEmpty(option.MountKey))
        {
            var starHit = TitleMenuLayout.Paint("Favourite", row, Color.clear);
            var hit = starHit.GetComponent<Image>();
            hit.raycastTarget = true;
            hit.canvasRenderer.cullTransparentMesh = false;
            var right = new Vector2(1f, 0.5f);
            if (_browser) TitleMenu.Place(starHit, Vector2.one, Vector2.one, new Vector2(-2f, -2f) * s, new Vector2(30f, 30f) * s);
            else TitleMenu.Place(starHit, right, right, new Vector2(-4f * s, 0f), new Vector2(30f, 34f) * s);
            var starButton = starHit.gameObject.AddComponent<Button>();
            starButton.targetGraphic = hit;
            starButton.transition = Selectable.Transition.None;
            starButton.navigation = new Navigation { mode = Navigation.Mode.None };
            starButton.onClick.AddListener(() => ToggleFavourite(option));
            var star = HangarUi.Rect("Star", starHit);
            TitleMenu.Place(star, Vector2.one * 0.5f, Vector2.one * 0.5f, Vector2.zero, Vector2.one * (16f * s));
            option.Star = star.gameObject.AddComponent<WeaponStarGraphic>();
            option.Star.color = _accent;
            option.Star.raycastTarget = false;
        }
        var rule = TitleMenuLayout.Paint("Row rule", row, new Color(1f, 1f, 1f, 0.05f));
        rule.anchorMin = Vector2.zero;
        rule.anchorMax = new Vector2(1f, 0f);
        rule.offsetMin = new Vector2(10f * s, 0f);
        rule.offsetMax = new Vector2(-4f * s, 1f * s);
        if (_browser) PlaceCardContents(option);
    }

    // Shrink a long name or detail before cutting it off.
    private static void Fit(TMP_Text text, float smallest)
    {
        text.fontSizeMax = text.fontSize;
        text.fontSizeMin = text.fontSize * smallest;
        text.enableAutoSizing = true;
    }

    private void AddHeader(WeaponSection section, string text, float s)
    {
        var header = HangarUi.Label(text, _content, _font, 11f * s, TitleMenuLayout.Dim);
        header.fontStyle = FontStyles.Bold;
        header.characterSpacing = 4f;
        var rect = header.rectTransform;
        rect.anchorMin = TopLeft;
        rect.anchorMax = Vector2.one;
        rect.pivot = TopLeft;
        rect.sizeDelta = new Vector2(-20f * s, WeaponPickerOptions.SectionHeight * s);
        var rule = TitleMenuLayout.Paint("Section divider", rect, new Color(1f, 1f, 1f, 0.14f));
        rule.anchorMin = new Vector2(0f, 0.5f);
        rule.anchorMax = new Vector2(1f, 0.5f);
        rule.offsetMin = new Vector2(header.GetPreferredValues(text).x + 10f * s, 0f);
        rule.offsetMax = new Vector2(0f, s);
        _headers.Add(section, rect);
    }

    private void ToggleFavourite(Option option)
    {
        if (string.IsNullOrEmpty(option.MountKey)) return;
        if (PresetStore.Edit(file =>
        {
            if (!file.Favourites.Remove(option.MountKey)) file.Favourites.Add(option.MountKey);
        })) Filter(option);
    }

    private Color IconTint()
    {
        // A white or grey info-box tint would just reproduce the problem; fall back to the accent.
        Color c = _iconColor;
        bool neutral = Mathf.Abs(c.r - c.g) < 0.05f && Mathf.Abs(c.g - c.b) < 0.05f;
        Color tint = Color.Lerp(neutral ? _accent : c, Color.white, 0.56f);
        tint.a = 1f;
        return tint;
    }

    private void SetIcon(Option row, Sprite art, bool highlighted)
    {
        bool converted = art != row.IconSource;
        row.Icon.sprite = art;
        row.Icon.material = converted ? null : _iconMaterial;
        row.IconRest = converted ? IconTint() : _iconColor;
        row.Icon.color = highlighted ? Color.white : row.IconRest;
    }

    private void LateUpdate()
    {
        if (Current != this || Time.frameCount <= _opened + 1) return;
        if (_waitingForFavourites && PresetStore.TryGet(out _))
            Filter(_cursorIndex >= 0 && _cursorIndex < _shown.Count ? _shown[_cursorIndex] : null);
        float top = _content.anchoredPosition.y, bottom = top + _scroll.viewport.rect.height;
        if (bottom <= top) return;
        bool converted = false;
        for (int i = 0; i < _shown.Count; i++)
        {
            Option row = _shown[i];
            float y = -row.Row.anchoredPosition.y;
            if (y >= bottom) break;
            if (!row.IconPending || y + _rowHeight <= top) continue;
            if (!WeaponIcons.TryCached(row.IconSource, out Sprite art))
            {
                if (converted) continue;
                art = WeaponIcons.LineArt(row.IconSource);
                converted = true;
            }
            row.IconPending = false;
            SetIcon(row, art, i == _cursorIndex || row.Index == _dropdown.value);
            if (_browser && row == _detailOption) RefreshDetailIcon();
        }
    }

    private void SetTab(int tab)
    {
        _tab = tab;
        Filter();
    }

    private void Filter(Option keep = null)
    {
        var keys = new List<(string, WeaponCategory?)>(_options.Count);
        var flags = new List<(bool, bool, bool)>(_options.Count);
        _waitingForFavourites = !PresetStore.TryGet(out PresetFile file);
        var favourites = _waitingForFavourites ? null : new HashSet<string>(file.Favourites, StringComparer.Ordinal);
        foreach (Option option in _options)
        {
            option.Favourite = favourites?.Contains(option.MountKey) == true;
            keys.Add((option.Key, option.Category));
            flags.Add((option.Mount == null, option.Favourite, option.Standard));
        }
        List<int> visible = WeaponPickerOptions.Visible(keys, _tab, HangarListOptions.SearchKey(_search.text));
        _shown.Clear();
        foreach (Option option in _options) option.Row.gameObject.SetActive(false);
        foreach (RectTransform header in _headers.Values) header.gameObject.SetActive(false);
        _sectionCount = 0;
        WeaponSection last = WeaponSection.Empty;
        float y = 0f;
        var entries = WeaponPickerOptions.Sections(visible, flags);
        if (_browser) _cells = WeaponPickerOptions.CardCells(entries, _columns);
        float pitch = _rowHeight + (_browser ? WeaponPickerOptions.CardGap * _scale : 0f);
        for (int at = 0; at < entries.Count; at++)
        {
            var (i, section) = entries[at];
            if (at > 0 && (!_browser || _cells[at].Row != _cells[at - 1].Row)) y += pitch;
            if (section != last)
            {
                var header = _headers[section];
                header.gameObject.SetActive(true);
                header.anchoredPosition = new Vector2(10f * _scale, -y);
                y += WeaponPickerOptions.SectionHeight * _scale;
                _sectionCount++;
                last = section;
            }
            Option option = _options[i];
            _shown.Add(option);
            option.Row.gameObject.SetActive(true);
            float x = _browser ? _cells[at].Column * (_cardWidth + WeaponPickerOptions.CardGap * _scale) : 0f;
            option.Row.anchoredPosition = new Vector2(x, -y);
        }
        if (entries.Count > 0) y += _rowHeight;
        _content.sizeDelta = new Vector2(0f, y);
        _content.anchoredPosition = Vector2.zero;
        foreach (var (label, line, tab) in _tabs)
        {
            bool on = tab == _tab;
            label.color = on ? TitleMenuLayout.Bright : TitleMenuLayout.Dim;
            line.gameObject.SetActive(on);
        }
        int current = _shown.FindIndex(o => o.Index == _dropdown.value);
        _selected.gameObject.SetActive(current >= 0);
        if (current >= 0) _selected.anchoredPosition = _shown[current].Row.anchoredPosition;
        // With a search typed, Enter takes the first real weapon; otherwise it starts on the current one.
        _cursorIndex = keep != null ? _shown.IndexOf(keep) :
            _search.text.Length > 0 ? Math.Min(_shown.Count - 1, _shown.Count > 1 ? 1 : 0) : current;
        if (_browser)
        {
            _hoverCard = null;
            _keyboardCard = _cursorIndex >= 0 && _cursorIndex < _shown.Count ? _shown[_cursorIndex] : null;
        }
        Place();
        ShowCursor(scrollTo: true);
    }

    private void Place()
    {
        if (_panel == null || _dropdown == null) return;
        if (_browser) return;
        float s = _scale;
        Vector2 size = new(WeaponPickerOptions.Width * s, WeaponPickerOptions.PanelHeight(_shown.Count, s, _sectionCount));
        Rect area = _root.rect;
        float x, y, margin = 8f * s;
        if (_calloutAnchor.HasValue)
        {
            size.x = Mathf.Min(size.x, Mathf.Max(1f, area.width - 2f * margin));
            size.y = Mathf.Min(size.y, Mathf.Max(1f, area.height - 2f * margin));
        }
        _panel.sizeDelta = size;
        if (_calloutAnchor.HasValue &&
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, _calloutAnchor.Value, _uiCamera, out Vector2 point))
        {
            point -= area.min;
            float gap = 22f * s;
            x = point.x + gap + size.x <= area.width - margin ? point.x + gap : point.x - size.x - gap;
            y = point.y - size.y * 0.5f;
        }
        else
        {
            // Bottom-bar slots keep the existing placement above the full slot title.
            ((RectTransform)_selector.transform).GetWorldCorners(_slotCorners);
            Vector2 topLeft = _root.InverseTransformPoint(_slotCorners[1]);
            x = topLeft.x - area.xMin;
            y = topLeft.y - area.yMin + 6f * s;
        }
        x = Mathf.Clamp(x, margin, Mathf.Max(margin, area.width - size.x - margin));
        y = Mathf.Clamp(y, margin, Mathf.Max(margin, area.height - size.y - margin));
        _panel.anchoredPosition = new Vector2(x, y);
    }

    private void HoverRow(Option option, bool fromMouse)
    {
        int index = _shown.IndexOf(option);
        if (index < 0) return;
        if (_browser && fromMouse) _hoverCard = option;
        _cursorIndex = index;
        ShowCursor(scrollTo: !fromMouse);
    }

    private void ShowCursor(bool scrollTo)
    {
        bool show = _cursorIndex >= 0 && _cursorIndex < _shown.Count;
        for (int i = 0; i < _shown.Count; i++)
        {
            Option row = _shown[i];
            if (row.Icon != null) row.Icon.color = i == _cursorIndex || row.Index == _dropdown.value ? Color.white : row.IconRest;
            if (row.Star == null) continue;
            row.Star.Filled = row.Favourite;
            row.Star.enabled = row.Favourite || i == _cursorIndex;
        }
        _cursor.gameObject.SetActive(show);
        if (_browser) ShowBrowserDetail(show ? _shown[_cursorIndex] : _options.Find(o => o.Index == _dropdown.value));
        if (!show) return;
        Option option = _shown[_cursorIndex];
        _cursor.anchoredPosition = option.Row.anchoredPosition;
        // The game's own info box under the loadout bar shows the weapon's image and stats.
        NotifyHover(_selector, option.Mount);
        if (!scrollTo) return;
        var viewport = (RectTransform)_scroll.viewport;
        float top = -option.Row.anchoredPosition.y, bottom = top + _rowHeight;
        float offset = _content.anchoredPosition.y, height = viewport.rect.height;
        if (top < offset) offset = top;
        else if (bottom > offset + height) offset = bottom - height;
        _content.anchoredPosition = new Vector2(0f, Mathf.Clamp(offset, 0f, Mathf.Max(0f, _content.sizeDelta.y - height)));
    }

    private void Update()
    {
        if (_dropdown == null || !_dropdown.isActiveAndEnabled || _selector == null)
        {
            Close(apply: -1);
            return;
        }
        if (Time.frameCount == _opened) return; // the click that opened us
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            _escapeHeld = true;
            Close(apply: -1);
            return;
        }
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
        {
            if (_cursorIndex >= 0 && _cursorIndex < _shown.Count) Close(_shown[_cursorIndex].Index);
            return;
        }
        if (Input.GetKeyDown(KeyCode.F) && !HangarList.Typing && _cursorIndex >= 0 && _cursorIndex < _shown.Count)
        {
            ToggleFavourite(_shown[_cursorIndex]);
            return;
        }
        int step = Input.GetKeyDown(KeyCode.DownArrow) ? 1 : Input.GetKeyDown(KeyCode.UpArrow) ? -1 :
            Input.GetKeyDown(KeyCode.PageDown) ? 8 : Input.GetKeyDown(KeyCode.PageUp) ? -8 : 0;
        int across = _browser ? (Input.GetKeyDown(KeyCode.RightArrow) ? 1 : Input.GetKeyDown(KeyCode.LeftArrow) ? -1 : 0) : 0;
        if (_browser && Math.Abs(step) == 8)
            step = Math.Sign(step) * Mathf.Max(1, Mathf.FloorToInt(_scroll.viewport.rect.height /
                (_rowHeight + WeaponPickerOptions.CardGap * _scale)));
        if (step != 0 || across != 0)
        {
            _cursorIndex = _browser ? WeaponPickerOptions.MoveCard(_cells, _cursorIndex, across, step) :
                WeaponPickerOptions.Step(_cursorIndex, step, _shown.Count);
            if (_browser)
            {
                _hoverCard = null;
                _keyboardCard = _cursorIndex >= 0 ? _shown[_cursorIndex] : null;
            }
            ShowCursor(scrollTo: true);
        }
        if (Input.GetKeyDown(KeyCode.Tab))
        {
            // Tab / Shift+Tab cycle the category tabs.
            int at = _tabs.FindIndex(t => t.Tab == _tab);
            bool back = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            at = (at + (back ? _tabs.Count - 1 : 1)) % _tabs.Count;
            SetTab(_tabs[at].Tab);
            _search.ActivateInputField();
        }
        if (!_search.isFocused && EventSystem.current?.currentSelectedGameObject != _search.gameObject && Input.anyKeyDown &&
            !Input.GetMouseButtonDown(0) && !Input.GetMouseButtonDown(1)) _search.ActivateInputField();
    }

    // apply: the stock option index to select, or -1 to close without changing the slot.
    internal void Close(int apply)
    {
        if (Current == this) Current = null;
        try
        {
            if (apply >= 0 && _dropdown != null && apply < _dropdown.options.Count)
            {
                if (_dropdown.value != apply) _dropdown.value = apply; // runs the game's DropdownChanged
            }
            if (_selector != null)
                NotifyHover(_selector, _selector.GetValue());
        }
        catch (Exception error) { Plugin.Logger.LogWarning($"Weapon picker: {error.Message}"); }
        if (EventSystem.current != null && _search != null && EventSystem.current.currentSelectedGameObject == _search.gameObject)
            EventSystem.current.SetSelectedGameObject(null);
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (Current == this) Current = null;
    }
}
