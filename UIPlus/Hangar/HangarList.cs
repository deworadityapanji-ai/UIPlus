using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using HarmonyLib;
using NuclearOption.Networking;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UIPlus.Hangar;

internal interface IHangarListView
{
    bool Visible { get; }
    int Columns { get; }
    bool OwnsStockGrid();
    void Show(IReadOnlyList<HangarAircraft> matches);
    void Refresh(HangarAircraft row);
    void Focus(HangarAircraft row);
    void Tick();
    void Restore();
    // Undo stock tile pieces the game re-enabled while selecting, before this frame renders.
    void Tidy();
}

internal sealed class HangarList : MonoBehaviour
{
    private sealed class ReleasedStyleValues : AcceptableValueBase
    {
        public HangarListStyle[] AcceptableValues => HangarListOptions.ReleasedStyles;
        internal ReleasedStyleValues() : base(typeof(HangarListStyle)) { }
        public override object Clamp(object value)
        {
            var style = value is HangarListStyle saved ? HangarListOptions.ReleasedStyle(saved) : HangarListOptions.DefaultStyle;
            return IsValid(style) ? style : HangarListOptions.DefaultStyle;
        }
        public override bool IsValid(object value) => value is HangarListStyle style &&
            Array.IndexOf(AcceptableValues, style) >= 0;
        public override string ToDescriptionString() => "# Acceptable values: Vanilla, CompactGrid, SideListRank";
    }

    internal static ConfigEntry<HangarListStyle> Style;
    internal static ConfigEntry<WeaponSlotStyle> WeaponSlots;
    internal static ConfigEntry<PylonLabelStyle> PylonLabels;
    internal static ConfigEntry<WeaponPickerStyle> PickerStyle;
    internal static ConfigEntry<UnavailableAircraft> Unavailable;
    internal static ConfigEntry<string> FoldedRankGroups;
    internal static ConfigEntry<bool> FixWeaponScrolling, WeaponPicker, LiveryPicker, Presets,
        RandomFavouriteLivery, LiveryRandomButton, DragWeapons, SnapToPylon, WeaponCounts;
    internal static HangarList Current { get; private set; }
    internal static RectTransform PanelRect => Current != null ? (Current._view as CompactHangarGrid)?.PanelRect : null;
    private static CompactHangarGrid Grid => Current != null ? Current._view as CompactHangarGrid : null;
    internal static RectTransform SidePanelRect => Grid is CompactHangarGrid grid && grid.IsVisibleSide ? grid.PanelRect : null;
    internal static bool SetSideDescription(string text)
    {
        var grid = Grid;
        if (grid == null) return false;
        if (!grid.IsVisibleSide)
        {
            grid.SetDescription(null);
            return false;
        }
        return grid.SetDescription(text);
    }
    private static readonly FieldInfo StockButtons = AccessTools.Field(typeof(AircraftInventoryMenu), "listAircraftButtons");
    private static readonly FieldInfo SelectedType = AccessTools.Field(typeof(AircraftInventoryMenu), "selectedType");
    private static readonly FieldInfo SelectionMenu = AccessTools.Field(typeof(AircraftInventoryMenu), "selectionMenu");
    private static readonly HashSet<string> ReportedFallbacks = new();

    private readonly List<HangarAircraft> _rows = new(), _matches = new();
    private List<HangarAircraft> _display = new();
    private HangarListStyle _style;
    private readonly Dictionary<AircraftSelectionButton, HangarAircraft> _byButton = new();
    private Player _player;
    private AircraftInventoryMenu _inventory;
    private List<AircraftSelectionButton> _stock;
    private AircraftSelectionButton[] _initialButtons;
    private IHangarListView _view;
    private IEnumerator _builder;
    private HangarSearchField _search;
    private Exception _refreshError;
    private int _buildFrame;
    private CanvasGroup _veil;
    private bool _veilAdded, _veilRaycasts;
    private float _veilAlpha;
    private bool _refresh, _checkGrid, _submit, _escapeHeld;
    private UnavailableAircraft _listedAs;

    internal static void Bind(ConfigFile config)
    {
        FoldedRankGroups = config.Bind(HangarListOptions.Section, "FoldedRankGroups", "",
            "Collapsed rank headers, as comma-separated rank numbers. Updated when a header is clicked.");
        WeaponSlots = config.Bind(HangarListOptions.Section, "WeaponSlots", PylonLayout.DefaultStyle,
            "Show stock weapon slots, aircraft pylon markers, or both. Markers only keeps the bar when the custom picker is off.");
        PylonLabels = config.Bind(HangarListOptions.Section, "PylonLabels", PylonLayout.DefaultLabelStyle,
            "Place callouts close to their pylons, arrange them in columns beside the aircraft, or hide them and keep just the markers.");
        Presets = config.Bind(HangarListOptions.Section, "LoadoutPresets", true,
            "Save and apply personal loadout presets at airbases. Open aircraft selection to show the panel.");
        Style = config.Bind(HangarListOptions.Section, HangarListOptions.Key, HangarListOptions.DefaultStyle,
            new ConfigDescription("Aircraft list at an airbase: Vanilla, Compact grid, or Side list by rank. Applies the next time you open the aircraft selection screen.",
                new ReleasedStyleValues()));
        Unavailable = config.Bind(HangarListOptions.Section, "UnavailableAircraft", UnavailableAircraft.Fade,
            "Aircraft this airbase cannot launch: fade them in the list, or hide them. Has no effect on the Vanilla list.");
        WeaponPicker = config.Bind(HangarListOptions.Section, "WeaponPicker", true,
            "Open a searchable, categorised weapon list when you click a weapon slot, instead of the stock dropdown.");
        PickerStyle = config.Bind(HangarListOptions.Section, "WeaponPickerStyle", WeaponPickerOptions.DefaultStyle,
            "Choose the compact weapon popup or the full browser. Applies the next time the picker opens.");
        LiveryPicker = config.Bind(HangarListOptions.Section, "LiveryPicker", true,
            "Open a searchable livery list at the airbase instead of the stock dropdown.");
        FixWeaponScrolling = config.Bind(HangarListOptions.Section, "FixWeaponListScrolling", true,
            "Let the wheel scroll open weapon lists and start their scrollbar at the top. Applies when the weapon list opens.");
        RandomFavouriteLivery = config.Bind(HangarListOptions.Section, "RandomFavouriteLivery", true,
            "Start with a random one of your favourite liveries each time you select an aircraft. Does nothing for aircraft without favourites. Star liveries in the livery picker.");
        LiveryRandomButton = config.Bind(HangarListOptions.Section, "LiveryRandomButton", true,
            "Show a button beside the livery that picks another one at random: from your favourites when you have some, otherwise from all of them.");
        DragWeapons = config.Bind(HangarListOptions.Section, "DragWeapons", true,
            "Drag a weapon from one pylon marker to another to copy it. Right-click a marker to empty that pylon.");
        SnapToPylon = config.Bind(HangarListOptions.Section, "SnapToPylon", true,
            "While dragging, preview the weapon on the nearest pylon that takes it. If the same rack does not fit there, use the closest rack of the same weapon.");
        WeaponCounts = config.Bind(HangarListOptions.Section, "PylonWeaponCounts", true,
            "Show how many weapons each pylon marker carries.");
        PresetStore.Warm();
    }

    internal static void StartFor(AircraftInventoryMenu inventory, Player player)
    {
        HangarListStyle wanted = HangarListOptions.ReleasedStyle(Style?.Value ?? HangarListStyle.Vanilla);
        if (wanted == HangarListStyle.Vanilla) return;
        using var timing = new UiTiming("hangar list install", perf: true);
        bool conflict = NewLoadoutsInstalled();
        HangarListStyle effective = HangarListOptions.EffectiveStyle(wanted, conflict, stockGrid: true);
        if (effective == HangarListStyle.Vanilla)
        {
            if (conflict) Report("New Loadouts is installed");
            return;
        }
        if (Current != null) Current.Stop();
        var session = inventory.gameObject.AddComponent<HangarList>();
        session._inventory = inventory;
        session._style = effective;
        session._player = player;
        session._stock = StockButtons?.GetValue(inventory) as List<AircraftSelectionButton>;
        session._initialButtons = session._stock?.ToArray();
        // Initialize can leave the old tiles awaiting Unity's end-of-frame destruction.
        session._buildFrame = Time.frameCount + 1;
        session.Veil(inventory.buttonsContainer);
        Current = session;
    }

    internal static bool NewLoadoutsInstalled()
    {
        foreach (var plugin in Chainloader.PluginInfos.Values)
        {
            var info = plugin.Metadata;
            if (info.GUID.Equals("NewLoadouts", StringComparison.OrdinalIgnoreCase) ||
                info.GUID.EndsWith(".NewLoadouts", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(info.Name, "New Loadouts", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(plugin.Instance?.GetType().Assembly.GetName().Name, "NewLoadouts", StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    internal static void BeforeInitialize(AircraftInventoryMenu inventory)
    {
        if (Current != null && Current._inventory == inventory) Current.Stop();
    }

    private void LateUpdate()
    {
        try
        {
            if (_refreshError != null)
            {
                Report("the stock aircraft readout changed: " + _refreshError.Message);
                Stop();
                return;
            }
            if (_view == null)
            {
                if (Time.frameCount >= _buildFrame) Build();
                if (_view == null) return;
            }
            bool firstLayout = _builder != null;
            if (firstLayout)
            {
                using (new UiTiming("hangar grid build slice", perf: true))
                    if (_builder.MoveNext()) return;
                _builder = null;
                RefreshRows(); // The filter needs to know what this airbase can launch.
                Filter("");
                _refresh = _checkGrid = true;
                Unveil();
            }
            if (_checkGrid && (StockButtons.GetValue(_inventory) != _stock || !_view.OwnsStockGrid()))
            {
                Report("another mod changed the aircraft buttons or their container");
                Stop();
                return;
            }
            _checkGrid = false;
            if (_refresh)
            {
                using var timing = firstLayout ? new UiTiming("hangar first roster refresh", perf: true) : default;
                _refresh = false;
                bool changed = RefreshRows();
                foreach (HangarAircraft row in _rows) _view.Refresh(row);
                if (changed) Filter(_search != null ? _search.text : "");
            }
            if (_listedAs != Unavailable.Value) Filter(_search != null ? _search.text : "");
            using (firstLayout ? new UiTiming("hangar first list layout", perf: true) : default)
                _view.Tick();
            if (!_view.Visible)
            {
                _submit = false;
                return;
            }
            UpdateSearchFocus();
            if (_submit)
            {
                _submit = false;
                if (_matches.Count > 0)
                {
                    HangarAircraft row = _matches[0];
                    Select(row);
                    _view.Focus(row);
                }
            }
            else if (!WeaponDropdownScroll.Open && !OtherFieldFocused())
            {
                Vector2Int move = ReadDirection();
                if (move != Vector2Int.zero)
                {
                    int current = _matches.FindIndex(row => row.Selected);
                    int next = HangarListOptions.Move(current, move.x, move.y, _matches.Count, _view.Columns);
                    if (next >= 0)
                    {
                        Select(_matches[next]);
                        _view.Focus(_matches[next]);
                    }
                }
            }
        }
        catch (Exception error)
        {
            Report("the hangar list could not be applied: " + error.Message);
            Stop();
        }
    }

    private void Build()
    {
        using var timing = new UiTiming("hangar roster model", perf: true);
        HangarFamilies families = null;
        bool stockGrid = SelectedType != null && _player != null && SameButtons() &&
            CompactHangarGrid.IsStockGrid(_inventory, _stock, out families);
        _initialButtons = null;
        if (HangarListOptions.EffectiveStyle(_style, false, stockGrid) == HangarListStyle.Vanilla)
        {
            Report("the inventory does not contain the stock aircraft grid");
            Stop();
            return;
        }
        var overrides = HangarListOptions.ParseRoleOverrides("");
        var menu = SelectionMenu?.GetValue(_inventory) as AircraftSelectionMenu;
        foreach (AircraftSelectionButton tile in _stock)
        {
            if (tile.transform.parent != _inventory.buttonsContainer) continue;
            // Variants follow the aircraft they belong to.
            families.Variants.TryGetValue(tile, out var variants);
            AddRow(tile, variants != null ? menu : null);
            if (variants != null)
                foreach (AircraftSelectionButton variant in variants) AddRow(variant, null);
        }

        void AddRow(AircraftSelectionButton tile, AircraftSelectionMenu familyMenu)
        {
            var row = new HangarAircraft(tile, overrides, familyMenu);
            _rows.Add(row);
            _byButton.Add(tile, row);
        }

        bool byRole = _style == HangarListStyle.SideListRole, side = byRole || _style == HangarListStyle.SideListRank;
        _display = byRole ? HangarListOptions.ByKey(_rows, row => (int)row.Role * 1000 + row.Rank)
            : side ? HangarListOptions.ByRank(_rows, row => row.Rank) : new List<HangarAircraft>(_rows);
        var grid = new CompactHangarGrid(this, _inventory, _stock, side, byRole);
        _view = grid; // Make the partially built view restorable if a prefab has unexpected fields.
        _builder = grid.Build(_rows);
    }

    private bool SameButtons()
    {
        if (_initialButtons == null || StockButtons.GetValue(_inventory) != _stock || _initialButtons.Length != _stock.Count)
            return false;
        for (int i = 0; i < _initialButtons.Length; i++)
            if (_initialButtons[i] != _stock[i]) return false;
        return true;
    }

    internal void BindSearch(HangarSearchField search) => _search = search;

    internal void Filter(string text)
    {
        string query = HangarListOptions.SearchKey(text);
        _listedAs = Unavailable.Value;
        bool any = _display.Exists(row => row.Available);
        _matches.Clear();
        foreach (HangarAircraft row in _display)
            if (HangarListOptions.Listed(_listedAs, row.Available, any) &&
                HangarListOptions.Matches(row.CodeKey, row.NameKey, query)) _matches.Add(row);
        _view?.Show(_matches);
    }

    // True when the airbase can launch different aircraft than before.
    private bool RefreshRows()
    {
        AircraftDefinition selected = SelectedType?.GetValue(_inventory) as AircraftDefinition;
        bool changed = false;
        foreach (HangarAircraft row in _rows)
        {
            bool before = row.Available;
            row.Refresh(_player, selected);
            changed |= before != row.Available;
        }
        return changed;
    }

    internal void SearchKey(bool escape, bool enter)
    {
        switch (HangarListOptions.SearchAction(true, escape, enter, _matches.Count))
        {
            case HangarSearchAction.Clear:
                _escapeHeld = true;
                _search.text = "";
                break;
            case HangarSearchAction.SelectFirst:
                _submit = true;
                break;
        }
    }

    private bool SearchActive => isActiveAndEnabled && _search != null && _search.isActiveAndEnabled;
    internal static bool Typing => global::UIPlus.Hangar.WeaponPicker.Typing ||
        global::UIPlus.Hangar.LiveryPicker.Typing || LoadoutPresetPanel.Typing || ListTyping;
    private static bool ListTyping => Current != null && Current.SearchActive && Current._search.isFocused &&
        EventSystem.current != null && EventSystem.current.currentSelectedGameObject == Current._search.gameObject;

    // Only the Escape press the field consumed can outlive focus, since Rewired Pause may be held.
    internal static bool ConsumesEscape => global::UIPlus.Hangar.WeaponPicker.ConsumesEscape ||
        global::UIPlus.Hangar.LiveryPicker.ConsumesEscape || LoadoutPresetPanel.ConsumesEscape || PylonMarkers.ConsumesEscape || Typing || (Current != null && Current.SearchActive &&
        Current._escapeHeld && Input.GetKey(KeyCode.Escape));

    internal void ClearEscape() => _escapeHeld = false;

    private void UpdateSearchFocus()
    {
        if (!Input.GetKey(KeyCode.Escape)) _escapeHeld = false;
        var events = EventSystem.current;
        if (events == null || !SearchActive) return;
        if (events.currentSelectedGameObject == _search.gameObject && Input.GetMouseButtonDown(0))
        {
            Canvas canvas = _search.GetComponentInParent<Canvas>()?.rootCanvas;
            Camera camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            if (!RectTransformUtility.RectangleContainsScreenPoint((RectTransform)_search.transform, Input.mousePosition, camera))
                events.SetSelectedGameObject(null);
        }
        if (Typing || WeaponDropdownScroll.Open || OtherFieldFocused()) return;
        bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
        if (Input.GetKeyDown(KeyCode.Slash) || (ctrl && Input.GetKeyDown(KeyCode.F)))
        {
            events.SetSelectedGameObject(_search.gameObject);
            _search.ActivateInputField();
        }
    }

    private bool OtherFieldFocused()
    {
        GameObject selected = EventSystem.current?.currentSelectedGameObject;
        if (selected == null || selected == _search.gameObject) return false;
        return (selected.TryGetComponent(out TMP_InputField tmp) && tmp.isFocused) ||
            (selected.TryGetComponent(out InputField legacy) && legacy.isFocused);
    }

    private static Vector2Int ReadDirection()
    {
        if (Input.GetKeyDown(KeyCode.LeftArrow)) return Vector2Int.left;
        if (Input.GetKeyDown(KeyCode.RightArrow)) return Vector2Int.right;
        if (Input.GetKeyDown(KeyCode.UpArrow)) return Vector2Int.down;
        if (Input.GetKeyDown(KeyCode.DownArrow)) return Vector2Int.up;
        var sticks = GameManager.playerInput?.controllers.Joysticks;
        if (sticks == null) return Vector2Int.zero;
        for (int j = 0; j < sticks.Count; j++)
        {
            var pads = sticks[j].DirectionalPads;
            for (int i = 0; i < pads.Count; i++)
            {
                var pad = pads[i];
                if (pad.buttonLeft?.justPressed == true) return Vector2Int.left;
                if (pad.buttonRight?.justPressed == true) return Vector2Int.right;
                if (pad.buttonUp?.justPressed == true) return Vector2Int.down;
                if (pad.buttonDown?.justPressed == true) return Vector2Int.up;
            }
        }
        return Vector2Int.zero;
    }

    internal static string DisplayName(AircraftSelectionButton tile) =>
        Current != null && Current._view != null && Current._byButton.TryGetValue(tile, out HangarAircraft row) &&
        row.Name != row.Code ? row.Name : null;

    internal void Select(HangarAircraft row)
    {
        if (row.Source != null && row.Source.isActiveAndEnabled)
            _inventory.OnAircraftButtonClick(row.Source);
        // Keyboard and search selections run in LateUpdate, after the view's own pass this frame.
        _view?.Tidy();
    }

    internal void HierarchyChanged() => _checkGrid = true;

    internal static void InventoryChanged(AircraftInventoryMenu inventory)
    {
        if (Current == null || Current._inventory != inventory) return;
        Current._refresh = Current._checkGrid = true;
    }

    internal static void OwnedChanged(AircraftSelectionButton tile)
    {
        var session = Current;
        if (session == null || session._view == null || session._builder != null || session._refresh || session._refreshError != null ||
            !session._byButton.TryGetValue(tile, out HangarAircraft row)) return;
        // The stock tile already updates ownership at its own cadence. Update just this row.
        try
        {
            row.Refresh(session._player, SelectedType.GetValue(session._inventory) as AircraftDefinition);
            session._view.Refresh(row);
        }
        catch (Exception error)
        {
            // Defer restoration until we're outside the game's UpdateOwned call.
            session._refreshError = error;
        }
    }

    private static void Report(string reason)
    {
        if (ReportedFallbacks.Add(reason)) Plugin.Logger.LogInfo($"Hangar list: using Vanilla because {reason}.");
    }

    // The custom list is built a frame after the game creates its tiles; keep the stock grid
    // invisible in between so it doesn't flash on screen.
    private void Veil(Transform container)
    {
        if (container == null) return;
        _veil = container.GetComponent<CanvasGroup>();
        _veilAdded = _veil == null;
        if (_veilAdded) _veil = container.gameObject.AddComponent<CanvasGroup>();
        _veilAlpha = _veil.alpha;
        _veilRaycasts = _veil.blocksRaycasts;
        _veil.alpha = 0f;
        _veil.blocksRaycasts = false;
    }

    private void Unveil()
    {
        if (_veil == null) return;
        _veil.alpha = _veilAlpha;
        _veil.blocksRaycasts = _veilRaycasts;
        if (_veilAdded) Destroy(_veil);
        _veil = null;
    }

    private void Stop()
    {
        Unveil();
        if (Current == this) Current = null;
        enabled = false;
        _builder = null;
        _view?.Restore();
        _view = null;
        Destroy(this);
    }

    private void OnDisable() => (_view as CompactHangarGrid)?.RestoreBottomLayout();

    private void OnDestroy()
    {
        if (Current == this) Current = null;
        (_view as CompactHangarGrid)?.RestoreBottomLayout();
        (_view as CompactHangarGrid)?.UnshiftKillFeed();
        // The whole inventory is destroyed when the game closes the selection screen.
    }
}
