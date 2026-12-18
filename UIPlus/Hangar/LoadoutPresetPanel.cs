using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using BepInEx.Bootstrap;
using HarmonyLib;
using TMPro;
using UIPlus.Menu;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UIPlus.Hangar;

internal sealed class LoadoutPresetPanel : MonoBehaviour
{
    private sealed class EditGesture : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        internal LoadoutPresetPanel Panel;
        internal Action Open;
        internal TMP_Text Glyph;
        private bool _hovered, _applied;

        public void OnPointerEnter(PointerEventData data) { _hovered = true; Refresh(); }
        public void OnPointerExit(PointerEventData data) { _hovered = false; Refresh(); }
        internal void Applied(bool applied) { _applied = applied; Refresh(); }
        private void Refresh()
        {
            Glyph.color = _hovered || _applied ? TitleMenuLayout.Bright : TitleMenuLayout.Dim;
        }
    }

    private sealed class NameField : TMP_InputField
    {
        internal Action<string> Confirm;
        internal Action Cancel;

        public override void OnUpdateSelected(BaseEventData data)
        {
            bool escape = isFocused && Input.GetKeyDown(KeyCode.Escape);
            bool enter = isFocused && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter));
            base.OnUpdateSelected(data);
            if (escape)
            {
                _escapeHeld = true;
                Cancel?.Invoke();
            }
            else if (enter && !isFocused) Confirm?.Invoke(text);
        }
    }

    private static readonly Vector2 Top = new(0f, 1f);
    private static NameField _editing;
    private static LoadoutPresetPanel _openActions;
    private static bool _reportedDismissal;
    private static bool _escapeHeld, _reportedConflict;
    internal static bool Typing => _editing != null && _editing.isActiveAndEnabled && _editing.isFocused;
    internal static bool ConsumesEscape => Typing || (_openActions != null && _openActions.isActiveAndEnabled &&
        _openActions._panel != null && _openActions._panel.gameObject.activeInHierarchy) ||
        (_escapeHeld && (_escapeHeld = Input.GetKey(KeyCode.Escape)));

    private const string EditHint = "Right-click a preset (or ...) to edit";
    private readonly List<(TMP_Text Label, Image Fill, RectTransform Bar, PresetData Data, EditGesture Edit)> _marks = new();
    private readonly List<RaycastResult> _hits = new();
    private LoadoutSelector _selector;
    private StockLoadout _stock;
    private RectTransform _parent, _panel, _scrollFrame, _strip, _actions, _livery, _back;
    private float _panelDepth = -1f, _panelHeight = -1f;
    private Button _save;
    private TMP_Text _font, _status;
    private NameField _name;
    private Color _accent;
    private string _aircraft;
    private bool _dirty, _waitingForPresets;
    private int _buildFrame, _openedFrame;
    private bool _pendingReload;
    private List<string> _skipped;
    private int _skipIndex;

    internal static bool Allowed()
    {
        if (HangarList.Presets?.Value != true || GameManager.gameState == GameState.Editor) return false;
        bool conflict = HangarList.NewLoadoutsInstalled() || Chainloader.PluginInfos.Values.Any(p =>
            p.Metadata.GUID.IndexOf("LoadoutPresets", StringComparison.OrdinalIgnoreCase) >= 0 ||
            string.Equals(p.Metadata.Name, "Loadout Presets", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(p.Instance?.GetType().Assembly.GetName().Name, "LoadoutPresets", StringComparison.OrdinalIgnoreCase));
        if (conflict && !_reportedConflict)
        {
            _reportedConflict = true;
            Plugin.Logger.LogInfo("UI Plus loadout presets are disabled because LoadoutPresets or New Loadouts is installed.");
        }
        return !conflict;
    }

    internal static void Install(LoadoutSelector selector)
    {
        using var timing = new UiTiming("loadout presets install", perf: true);
        var view = selector.GetComponent<LoadoutPresetPanel>();
        if (view == null)
        {
            var menu = selector.GetComponentInParent<AircraftSelectionMenu>();
            if (!Allowed() || menu == null) return;
            var stock = new StockLoadout(selector);
            var livery = stock.Livery;
            if (livery == null || livery.captionText == null || livery.transform.parent?.parent is not RectTransform parent)
                return;
            view = selector.gameObject.AddComponent<LoadoutPresetPanel>();
            view._selector = selector;
            view._stock = stock;
            view._parent = parent;
            view._livery = livery.transform.parent as RectTransform;
            view._back = HangarHierarchy.For(menu).BackButton(menu);
            view._font = livery.captionText;
            view._buildFrame = Time.frameCount + 2;
        }
        if (view._panel != null)
        {
            if (view._aircraft == view._stock.AircraftKey) view.MarkDirty();
            else view.Reload();
        }
    }

    private void Build(RectTransform parent, TMP_Text font)
    {
        using var timing = new UiTiming("loadout presets panel", perf: true);
        _font = font;
        _accent = MenuSettings.ResolveAccent(MenuSettings.Accent.Value);
        _panel = TitleMenuLayout.Paint("UI Plus presets", parent, new Color(0.02f, 0.03f, 0.04f, 0.92f));
        _panel.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        _panel.gameObject.AddComponent<RectMask2D>();
        var title = HangarUi.Label("PRESETS", _panel, font, 13f, TitleMenuLayout.Bright);
        title.characterSpacing = 3f;
        title.fontStyle = FontStyles.Bold;
        TopStretch(title.rectTransform, 2f, 20f, 7f, 72f);
        var save = Button("SAVE", _panel, () => BeginName(null));
        _save = save.GetComponent<Button>();
        TitleMenu.Place(save, Vector2.one, Vector2.one, new Vector2(-5f, -2f), new Vector2(58f, 19f));
        TopStretch(TitleMenuLayout.Paint("Rule", _panel, _accent), 22f, 1f, 5f, 5f);

        var scrollFrame = TitleMenuLayout.Paint("Preset strip", _panel, new Color(1f, 1f, 1f, 0.025f));
        _scrollFrame = scrollFrame;
        scrollFrame.GetComponent<Image>().raycastTarget = true;
        TopStretch(scrollFrame, 26f, 25f, 5f, 5f);
        scrollFrame.gameObject.AddComponent<RectMask2D>();
        _strip = HangarUi.Rect("Preset chips", scrollFrame);
        TitleMenu.Place(_strip, Top, Top, Vector2.zero, new Vector2(0f, 25f));
        var scroll = scrollFrame.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = true;
        scroll.vertical = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 45f;
        scroll.viewport = scrollFrame;
        scroll.content = _strip;

        _status = HangarUi.Label("", _panel, font, 12f, TitleMenuLayout.Dim);
        _status.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
        _status.overflowMode = TextOverflowModes.Ellipsis;
        TopStretch(_status.rectTransform, 53f, 26f, 6f, 6f);
        var details = _status.gameObject.AddComponent<Button>();
        details.navigation = new Navigation { mode = Navigation.Mode.None };
        details.transition = Selectable.Transition.None;
        details.onClick.AddListener(NextSkipped);
        _actions = TitleMenuLayout.Paint("Preset actions", _panel, Color.clear);
        var actionHit = _actions.GetComponent<Image>();
        actionHit.raycastTarget = true;
        actionHit.canvasRenderer.cullTransparentMesh = false;
        _actions.gameObject.SetActive(false);
        LayoutPanel();
        _selector.onLoadoutChange += MarkDirty;
    }

    private static void TopStretch(RectTransform rect, float depth, float height, float left = 0f, float right = 0f)
    {
        rect.anchorMin = Top;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(left, -depth - height);
        rect.offsetMax = new Vector2(-right, -depth);
    }

    private void Reload(bool userChoice = false, [CallerMemberName] string caller = null)
    {
        string aircraft = _stock.AircraftKey;
        if (_openActions == this && !userChoice && _aircraft == aircraft)
        {
            _pendingReload = true;
            return;
        }
        _pendingReload = false;
        _aircraft = aircraft;
        _panel.gameObject.SetActive(HangarList.Presets.Value && !string.IsNullOrEmpty(_aircraft));
        _waitingForPresets = !PresetStore.TryGet(out PresetFile file);
        _save.interactable = !_waitingForPresets;
        ResetActions(_waitingForPresets ? "Loading presets..." : EditHint, userChoice, caller);
        if (!_panel.gameObject.activeSelf) return;
        Clear(_strip);
        _marks.Clear();
        if (_waitingForPresets) return;
        using var timing = new UiTiming("loadout preset chips", perf: true);
        file.Aircraft.TryGetValue(_aircraft, out AircraftPresets group);
        AddChip(LoadoutPresets.LastUsedName, group?.LastUsed, false);
        if (group != null)
            foreach (var item in group.Named.OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase))
                AddChip(item.Key, item.Value, true);
        ArrangeChips();
        MarkDirty();
    }

    private void LayoutPanel()
    {
        Rect parent = _parent.rect;
        float liveryBottom = _livery != null
            ? _parent.InverseTransformPoint(_livery.TransformPoint(_livery.rect.min)).y : parent.yMax - 80f;
        float backTop = _back != null
            ? _parent.InverseTransformPoint(_back.TransformPoint(_back.rect.max)).y : parent.yMin + 50f;
        float top = Mathf.Min(parent.yMax, liveryBottom) - 2f;
        float depth = parent.yMax - top;
        var fit = HangarBottomOptions.PresetFit(top - Mathf.Max(parent.yMin, backTop) - 4f);
        if (_panelDepth == depth && _panelHeight == fit.Height) return;
        _panelDepth = depth;
        _panelHeight = fit.Height;
        TopStretch(_panel, depth, fit.Height, 4f, 4f);
        TopStretch(_scrollFrame, 26f, fit.Row, 5f, 5f);
        TopStretch(_actions, 26f, fit.Row, 5f, 5f);
        TopStretch(_status.rectTransform, 28f + fit.Row, Mathf.Max(0f, fit.Height - 28f - fit.Row), 6f, 6f);
        _status.enabled = fit.Hint;
    }

    private void ArrangeChips()
    {
        const float rowHeight = 25f, gap = 3f;
        float x = 0f;
        foreach (var mark in _marks)
        {
            var chip = (RectTransform)mark.Label.transform.parent;
            chip.anchoredPosition = new Vector2(x, 0f);
            x += chip.rect.width + gap;
        }
        _strip.sizeDelta = new Vector2(x, rowHeight);
        _strip.anchoredPosition = Vector2.zero;
    }

    private void AddChip(string name, PresetData data, bool editable)
    {
        var chip = Button(name, _strip, () => Apply(data));
        var label = chip.GetComponentInChildren<TMP_Text>();
        bool hasMenu = editable || data != null;
        float width = Mathf.Clamp(label.GetPreferredValues(name).x + (hasMenu ? 40f : 18f), 64f, 144f);
        TitleMenu.Place(chip, Top, Top, Vector2.zero, new Vector2(width, 25f));
        chip.GetComponent<Button>().interactable = data != null;
        EditGesture edit = null;
        if (hasMenu)
        {
            HangarUi.Stretch(label.rectTransform, 4f, 0f, 24f, 0f);
            Action menu = editable ? () => EditMenu(name) : () => LastUsedMenu(data);
            var glyph = Button("...", chip, menu);
            var right = new Vector2(1f, 0.5f);
            TitleMenu.Place(glyph, right, right, new Vector2(-1f, 0f), new Vector2(22f, 23f));
            edit = chip.gameObject.AddComponent<EditGesture>();
            edit.Panel = this;
            edit.Open = menu;
            edit.Glyph = glyph.GetComponentInChildren<TMP_Text>();
            edit.Applied(false);
        }
        var bar = TitleMenuLayout.Paint("Current", chip, _accent);
        bar.anchorMin = Vector2.zero;
        bar.anchorMax = new Vector2(0f, 1f);
        bar.pivot = new Vector2(0f, 0.5f);
        bar.anchoredPosition = Vector2.zero;
        bar.sizeDelta = new Vector2(3f, 0f);
        bar.gameObject.SetActive(false);
        _marks.Add((label, chip.GetComponent<Image>(), bar, data, edit));
    }

    private RectTransform Button(string name, Transform parent, Action action)
    {
        var frame = TitleMenuLayout.Paint(name, parent, new Color(1f, 1f, 1f, 0.04f));
        var image = frame.GetComponent<Image>();
        image.raycastTarget = true;
        var hover = TitleMenuLayout.Paint("Hover", frame, Color.white);
        HangarUi.Stretch(hover);
        var button = frame.gameObject.AddComponent<Button>();
        button.targetGraphic = hover.GetComponent<Image>();
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.colors = new ColorBlock
        {
            normalColor = Color.clear, highlightedColor = new Color(1f, 1f, 1f, 0.07f),
            pressedColor = new Color(1f, 1f, 1f, 0.12f), selectedColor = Color.clear,
            disabledColor = Color.clear, colorMultiplier = 1f, fadeDuration = 0.08f,
        };
        button.onClick.AddListener(() => action());
        var label = HangarUi.Label(name, frame, _font, 12f, TitleMenuLayout.Bright);
        label.alignment = TextAlignmentOptions.Midline;
        HangarUi.Stretch(label.rectTransform, 4f, 0f, 4f, 0f);
        return frame;
    }

    private void EditMenu(string name)
    {
        BeginActions();
        Choice("Rename", 0, 3, () => BeginName(name));
        Choice("Delete", 1, 3, () => Confirm("Delete preset?", "Delete", () =>
            Commit(file => PresetStore.For(file, _aircraft).Named.Remove(name))));
        Choice("Cancel", 2, 3, () => ResetActions(EditHint, true));
    }

    private void LastUsedMenu(PresetData data)
    {
        BeginActions();
        Choice("Save as...", 0, 2, () => BeginName(null, data));
        Choice("Cancel", 1, 2, () => ResetActions(EditHint, true));
    }

    private void Choice(string label, int part, int parts, Action action)
    {
        var button = Button(label, _actions, action);
        button.anchorMin = new Vector2((float)part / parts, 0f);
        button.anchorMax = new Vector2((float)(part + 1) / parts, 1f);
        button.offsetMin = new Vector2(1f, 0f);
        button.offsetMax = new Vector2(-1f, 0f);
    }

    private void BeginName(string previous, PresetData copy = null)
    {
        BeginActions();
        var frame = TitleMenuLayout.Paint("Preset name", _actions, new Color(1f, 1f, 1f, 0.08f));
        HangarUi.Stretch(frame);
        frame.gameObject.SetActive(false);
        _name = frame.gameObject.AddComponent<NameField>();
        _name.targetGraphic = frame.GetComponent<Image>();
        _name.targetGraphic.raycastTarget = true;
        _name.lineType = TMP_InputField.LineType.SingleLine;
        _name.characterLimit = 40;
        _name.richText = false;
        _name.restoreOriginalTextOnEscape = false;
        var viewport = HangarUi.Rect("Name viewport", frame);
        viewport.gameObject.AddComponent<RectMask2D>();
        HangarUi.Stretch(viewport, 5f, 1f, 5f, 1f);
        var hint = HangarUi.Label("Preset name · Enter to save", viewport, _font, 12f, TitleMenuLayout.Dim);
        var text = HangarUi.Label("", viewport, _font, 13f, TitleMenuLayout.Bright);
        text.overflowMode = TextOverflowModes.Overflow;
        HangarUi.Stretch(hint.rectTransform);
        HangarUi.Stretch(text.rectTransform);
        _name.textViewport = viewport;
        _name.textComponent = text;
        _name.placeholder = hint;
        _name.text = previous ?? "";
        _name.Confirm = raw => SaveName(raw, previous, copy);
        _name.Cancel = () => ResetActions(EditHint, true);
        _editing = _name;
        frame.gameObject.SetActive(true);
        FocusName();
    }

    private void FocusName()
    {
        if (_name == null) return;
        EventSystem.current?.SetSelectedGameObject(_name.gameObject);
        _name.ActivateInputField();
    }

    private void SaveName(string raw, string previous, PresetData copy)
    {
        string name = LoadoutPresets.Name(raw);
        if (name.Length == 0)
        {
            _name.placeholder.GetComponent<TMP_Text>().text = "Enter a name. LAST USED is reserved.";
            _name.text = "";
            FocusName();
            return;
        }
        if (!PresetStore.TryGet(out PresetFile file)) return;
        file.Aircraft.TryGetValue(_aircraft, out AircraftPresets group);
        string existing = group?.Named.Keys.FirstOrDefault(key => string.Equals(key, name, StringComparison.OrdinalIgnoreCase));
        PresetData data = previous == null ? copy ?? Capture() :
            group != null && group.Named.TryGetValue(previous, out var original) ? original : null;
        if (data == null) { ResetActions("Could not read the loadout", true); return; }
        void DoSave() => Commit(file =>
        {
            var named = PresetStore.For(file, _aircraft).Named;
            if (previous != null) named.Remove(previous);
            if (existing != null) named.Remove(existing);
            named[name] = data;
        });
        if (existing != null && existing != previous) Confirm("Overwrite preset?", "Overwrite", DoSave);
        else DoSave();
    }

    private void Confirm(string prompt, string action, Action confirmed)
    {
        BeginActions();
        var label = HangarUi.Label(prompt, _actions, _font, 11f, TitleMenuLayout.Dim);
        label.rectTransform.anchorMin = Vector2.zero;
        label.rectTransform.anchorMax = new Vector2(0.49f, 1f);
        label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
        Choice(action, 2, 4, confirmed);
        Choice("Cancel", 3, 4, () => ResetActions(EditHint, true));
    }

    private void Commit(Action<PresetFile> edit)
    {
        if (PresetStore.Edit(edit)) Reload(true);
        else ResetActions("Could not write presets", true);
    }

    private PresetData Capture()
    {
        try { return _stock.Capture(); }
        catch (Exception error) { Plugin.Logger.LogWarning($"Loadout presets: could not read the current loadout. {error.Message}"); return null; }
    }

    internal void RecordLastUsed()
    {
        if (!HangarList.Presets.Value) return;
        string aircraft = _stock.AircraftKey;
        if (!string.IsNullOrEmpty(aircraft) && Capture() is PresetData data &&
            PresetStore.RecordLastUsed(aircraft, data) && _panel != null) Reload();
    }

    private void Apply(PresetData data)
    {
        if (data == null) return;
        try
        {
            WeaponDropdownScroll.CloseCustomPickers();
            var skipped = _stock.Apply(data);
            ResetActions(skipped.Count == 0 ? "Preset applied" : "Skipped: " + skipped[0], true);
            if (skipped.Count > 1)
            {
                _skipped = skipped;
                _skipIndex = -1;
                _status.raycastTarget = true;
                NextSkipped();
            }
            MarkDirty();
        }
        catch (Exception error)
        {
            ResetActions("Preset could not be fully applied", true);
            Plugin.Logger.LogWarning($"Loadout presets: {error.Message}");
        }
    }

    internal void MarkDirty() => _dirty = true;

    private void NextSkipped()
    {
        if (_skipped == null) return;
        _skipIndex = (_skipIndex + 1) % _skipped.Count;
        _status.text = $"Skipped {_skipIndex + 1}/{_skipped.Count}: {_skipped[_skipIndex]}  ›";
    }

    private void LateUpdate()
    {
        if (_panel == null)
        {
            if (Time.frameCount < _buildFrame || _parent == null || !HangarList.Presets.Value) return;
            try { Build(_parent, _font); Reload(); }
            catch (Exception error)
            {
                Plugin.Logger.LogWarning($"Loadout presets: {error.Message}");
                Destroy(this);
            }
            return;
        }
        if (_openActions != this && (_pendingReload || (_waitingForPresets && PresetStore.TryGet(out _)))) Reload();
        bool show = HangarList.Presets.Value && !string.IsNullOrEmpty(_aircraft);
        if (_panel.gameObject.activeSelf != show) _panel.gameObject.SetActive(show);
        if (!show)
        {
            if (_openActions == this) ResetActions(EditHint);
            return;
        }
        LayoutPanel();
        if (_openActions == this && Time.frameCount > _openedFrame)
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                _escapeHeld = true;
                ResetActions(EditHint, true);
            }
            // Openers use button-up. Only a new press can dismiss the actions.
            else if (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2))
            {
                var target = PointerTarget();
                if (target == null || !target.transform.IsChildOf(_actions)) ResetActions(EditHint, true);
            }
        }
        CheckRightClick();
        if (!_dirty) return;
        _dirty = false;
        var current = Capture();
        foreach (var (label, fill, bar, data, edit) in _marks)
        {
            bool matches = LoadoutPresets.Matches(data, current);
            bar.gameObject.SetActive(matches);
            fill.color = matches ? new Color(_accent.r, _accent.g, _accent.b, 0.16f) : new Color(1f, 1f, 1f, 0.04f);
            label.color = data != null ? TitleMenuLayout.Bright : TitleMenuLayout.Dim;
            if (edit != null) edit.Applied(matches);
        }
    }

    private void CheckRightClick()
    {
        // Some input modules don't dispatch a right-button click to uGUI. Raycast the
        // physical release once, including the glyph, and respect masks and popup blockers.
        if (!Input.GetMouseButtonUp(1) || WeaponDropdownScroll.Open || WeaponDropdownScroll.HangarPopup != null) return;
        EditGesture edit = PointerTarget()?.GetComponentInParent<EditGesture>();
        if (edit != null && edit.isActiveAndEnabled && edit.Panel == this) edit.Open?.Invoke();
    }

    private GameObject PointerTarget()
    {
        var events = EventSystem.current;
        if (events == null) return null;
        events.RaycastAll(new PointerEventData(events) { position = Input.mousePosition }, _hits);
        var target = _hits.Count > 0 ? _hits[0].gameObject : null;
        _hits.Clear();
        return target;
    }

    private void BeginActions()
    {
        ResetActions("", true);
        _openActions = this;
        _openedFrame = Time.frameCount;
        _scrollFrame.gameObject.SetActive(false);
        _actions.gameObject.SetActive(true);
    }

    private void ReleaseActions(bool userChoice, string caller)
    {
        if (_openActions != this) return;
        _openActions = null;
        if (userChoice || _reportedDismissal) return;
        _reportedDismissal = true;
        Plugin.Logger.LogDebug($"UI Plus preset actions dismissed by {caller}.");
    }

    private void ResetActions(string status, bool userChoice = false, [CallerMemberName] string caller = null)
    {
        ReleaseActions(userChoice, caller);
        if (_editing == _name) _editing = null;
        _name = null;
        Clear(_actions);
        _actions.gameObject.SetActive(false);
        _scrollFrame.gameObject.SetActive(true);
        _skipped = null;
        _status.raycastTarget = false;
        _status.text = status;
    }

    private static void Clear(Transform parent)
    {
        foreach (Transform child in parent)
        {
            child.gameObject.SetActive(false);
            Destroy(child.gameObject);
        }
    }

    private void OnDestroy()
    {
        ReleaseActions(false, nameof(OnDestroy));
        if (_editing == _name) _editing = null;
        if (_selector != null) _selector.onLoadoutChange -= MarkDirty;
        if (_panel != null) Destroy(_panel.gameObject);
    }
}

[HarmonyPatch(typeof(LoadoutSelector), nameof(LoadoutSelector.AssignAircraft))]
internal static class LoadoutPresetInstallPatch
{
    private static void Postfix(LoadoutSelector __instance)
    {
        try { LoadoutPresetPanel.Install(__instance); }
        catch (Exception error) { Plugin.Logger.LogWarning($"Loadout presets: {error.Message}"); }
    }
}

[HarmonyPatch(typeof(LoadoutSelector), nameof(LoadoutSelector.SelectLivery))]
internal static class LoadoutPresetLiveryPatch
{
    private static void Postfix(LoadoutSelector __instance) => __instance.GetComponent<LoadoutPresetPanel>()?.MarkDirty();
}

[HarmonyPatch(typeof(AircraftSelectionMenu), nameof(AircraftSelectionMenu.FlyAircraft))]
internal static class LoadoutPresetFlyPatch
{
    private static void Prefix(LoadoutSelector ___loadoutSelector)
    {
        try { ___loadoutSelector?.GetComponent<LoadoutPresetPanel>()?.RecordLastUsed(); }
        catch (Exception error) { Plugin.Logger.LogWarning($"Loadout presets: could not record Last used. {error.Message}"); }
    }
}
