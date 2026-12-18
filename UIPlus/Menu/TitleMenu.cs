using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Bootstrap;
using HarmonyLib;
using NuclearOption.UIStyleSystem;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace UIPlus.Menu;

[HarmonyPatch(typeof(MainMenu), "Start")]
internal static class TitleMenuStart
{
    private const string LayoutMod = "com.newmenulayout";
    private static bool _loggedConflict;
    private static TitleMenu _attached;
    private static bool _watching, _reported;
    private static int _sceneHandle;
    private static MenuStyle _wanted;
    private static MenuSide _wantedSide;
    private static float _reportAt;

    private static void Postfix(MainMenu __instance)
    {
        if (__instance.gameObject.scene.name != "MainMenu") return;
        // MainMenu Replacer only swaps the background, so the layout still applies alongside it.
        if (Chainloader.PluginInfos.ContainsKey(LayoutMod))
        {
            if (!_loggedConflict)
            {
                _loggedConflict = true;
                Plugin.Logger.LogInfo($"UI Plus is leaving the title menu layout to {LayoutMod}.");
            }
            return;
        }
        _attached = __instance.GetComponent<TitleMenu>() ?? __instance.gameObject.AddComponent<TitleMenu>();
    }

    // Runs from the plugin, so an inactive menu or a skipped Start is diagnosable too.
    internal static void CheckStartup()
    {
        Scene scene = SceneManager.GetActiveScene();
        MenuStyle style = MenuSettings.Style.Value;
        MenuSide side = MenuSettings.Side.Value;
        if (scene.name != "MainMenu" || style == MenuStyle.Vanilla || GameManager.IsHeadless)
        {
            _watching = false;
            return;
        }
        // Unity 6 can create the title before plugin patches are installed. Recover a missed Start.
        if (_attached == null && !Chainloader.PluginInfos.ContainsKey(LayoutMod))
            foreach (MainMenu menu in Resources.FindObjectsOfTypeAll<MainMenu>())
                if (menu != null && menu.gameObject.scene == scene) { Postfix(menu); break; }
        float now = Time.unscaledTime;
        if (!_watching || _sceneHandle != scene.handle || _wanted != style || _wantedSide != side)
        {
            _watching = true;
            _reported = false;
            _sceneHandle = scene.handle;
            _wanted = style;
            _wantedSide = side;
            _reportAt = now + 5f;
        }
        if (_reported || now < _reportAt) return;
        _reported = true;
        TitleMenu attached = _attached != null && _attached.gameObject.scene == scene ? _attached : null;
        if (attached != null && attached.HasLayout(style, side)) return;
        string reason = attached != null ? attached.StartupBlocker(style, side)
            : Chainloader.PluginInfos.ContainsKey(LayoutMod) ? $"layout compatibility skip ({LayoutMod})"
            : "TitleMenu component was not attached by MainMenu.Start";
        Plugin.Logger.LogInfo($"UI Plus title menu: {style} is still waiting after 5 s. {reason}.");
    }
}

// Lives on the stock menu, so neither UI objects nor input state outlive the title scene.
internal sealed class TitleMenu : MonoBehaviour
{
    private static readonly FieldInfo FirstLoad = AccessTools.Field(typeof(MainMenu), "firstLoadOverlay");
    private static readonly FieldInfo Overlay = AccessTools.Field(typeof(MainMenu), "overlayMenuLayer");
    private static readonly FieldInfo Missions = AccessTools.Field(typeof(MainMenu), "missionsButton");
    private static readonly string[] ModalFields =
        { "unableToConnect", "disconnectNotification", "roadmapPanel", "controlChangesPanel", "inputSystemUpdatePanel", "engineUpdatePanel", "openMissionEditorMenu" };

    private readonly List<GameObject> _modals = new();
    private readonly List<Selectable> _navigation = new();
    private int _barStart, _barEnd;
    private Selectable _lastBarItem;
    private GameObject _firstLoad;
    private Transform _overlay;
    private TitleMenuLayout _layout;
    private TitleMenuPanels _panels;
    private MenuSnapshot _snapshot;
    // A fresh (or restored) title screen has no installed custom layout.
    private MenuStyle? _built;
    private MenuSide _builtSide;
    private (MenuStyle Style, MenuSide Side)? _rejected;
    private Vector2 _lastMouse;
    private GameObject _lastHovered;
    private bool _blocked, _navigationDirty = true;
    private MenuAccent? _lastAccent;
    private bool _themeChanged;

    private void Awake()
    {
        var menu = GetComponent<MainMenu>();
        _firstLoad = FirstLoad?.GetValue(menu) as GameObject;
        _overlay = Overlay?.GetValue(menu) as Transform;
        FindModals(menu);
    }

    private void LateUpdate()
    {
        bool modal = FindOpenModal() != null;
        MenuStyle style = MenuSettings.Style?.Value ?? MenuLayout.DefaultStyle;
        MenuSide side = MenuSettings.Side?.Value ?? MenuLayout.DefaultSide;
        if (_rejected != (style, side)) _rejected = null;
        bool ready = (_built != style || _builtSide != side) && !_rejected.HasValue &&
            !modal && MainMenu.State == MainMenu.LoadingState.Loaded &&
            GameManager.gameState == GameState.Menu && (_firstLoad == null || !_firstLoad.activeInHierarchy);
        MenuStyleChange change = MenuLayout.StyleChange(_built, style, ready, _builtSide, side);
        if (change == MenuStyleChange.Restore)
        {
            RestoreLayout(captureLateRows: true);
            // Give Unity one frame to remove the old components before taking the next snapshot.
            return;
        }
        bool firstFrame = change == MenuStyleChange.Build;
        if (firstFrame)
        {
            try
            {
                BuildLayout(style, side);
                _built = style;
                _builtSide = side;
            }
            catch (Exception error)
            {
                RestoreLayout();
                _rejected = (style, side);
                Plugin.Logger.LogWarning($"UI Plus could not build {style} for the title menu. Restored Vanilla. {error}");
                return;
            }
        }
        if (_layout == null) return;

        bool modalClosed = _blocked && !modal;
        var controller = GameManager.playerInput?.controllers.GetLastActiveController();
        bool gamepad = controller?.type == Rewired.ControllerType.Joystick;
        var events = EventSystem.current;
        Vector2 mouse = Input.mousePosition;
        bool mouseMoved = !firstFrame && mouse != _lastMouse;
        _lastMouse = mouse;
        if (!firstFrame) _navigationDirty |= _layout.RefreshRows();
        RefreshAccent();
        _navigationDirty |= _panels.Tick(mouse, gamepad, modal);
        if (_navigationDirty && !modal)
        {
            _navigationDirty = false;
            RebuildNavigation();
        }
        if (_blocked != modal)
        {
            _blocked = modal;
            _layout.SetInput(!modal);
            if (modal)
            {
                _lastHovered = null;
                if (events != null && OwnsFocus(events.currentSelectedGameObject)) events.SetSelectedGameObject(null);
            }
        }

        if (!modal && events != null)
            UpdateFocus(events, mouse, mouseMoved, firstFrame, modalClosed, controller?.type);
        GameObject selected = !modal && events != null ? events.currentSelectedGameObject : null;
        if (_layout.IsBar && selected != null) RememberBarItem(selected);
        _layout.Highlight(selected);
        _panels.Highlight(selected);
    }

    internal bool HasLayout(MenuStyle style, MenuSide side) => _built == style && _builtSide == side && _layout != null;

    internal string StartupBlocker(MenuStyle style, MenuSide side)
    {
        if (!isActiveAndEnabled) return $"TitleMenu is inactive or disabled on '{gameObject.name}'";
        if (_rejected == (style, side)) return "the build was rejected and Vanilla was restored";
        GameObject modal = FindOpenModal();
        if (modal != null) return $"modal '{modal.name}' is open";
        if (_firstLoad != null && _firstLoad.activeInHierarchy) return $"startup overlay '{_firstLoad.name}' is active";
        var state = MainMenu.State;
        if (state != MainMenu.LoadingState.Loaded) return $"MainMenu.State is {state}";
        if (GameManager.gameState != GameState.Menu) return $"GameManager.gameState is {GameManager.gameState}";
        return $"layout is not installed (current layout: {_built?.ToString() ?? "stock"})";
    }

    private void UpdateFocus(EventSystem events, Vector2 mouse, bool mouseMoved, bool firstFrame,
        bool modalClosed, Rewired.ControllerType? controller)
    {
        GameObject selected = events.currentSelectedGameObject;
        // Vanilla selects Singleplayer when it loads. Custom styles wait for input instead.
        if (OwnsFocus(selected) && (firstFrame || !IsNavigable(selected)))
        {
            events.SetSelectedGameObject(null);
            selected = null;
        }

        bool clicked = Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2);
        bool navigationKey = PressedNavigationKey();
        GameObject hovered = mouseMoved || clicked ? _panels.HoverTarget(mouse) ?? _layout.HoverTarget(mouse) : null;
        if (hovered != null && (mouseMoved && !navigationKey || clicked && hovered == selected))
            _lastHovered = hovered;

        // The input module can clear selection on a background press. Keep the last usable mouse target.
        bool restoreLastHovered = clicked && hovered == null && IsNavigable(_lastHovered);
        bool startNavigation = navigationKey || (!mouseMoved && !clicked &&
            (controller == Rewired.ControllerType.Joystick || (modalClosed && controller == Rewired.ControllerType.Keyboard)));
        switch (MenuLayout.ChooseFocus(selected != null, mouseMoved && !navigationKey && hovered != null,
            restoreLastHovered, startNavigation))
        {
            case MenuFocus.Hovered:
                if (selected != hovered) events.SetSelectedGameObject(hovered);
                break;
            case MenuFocus.LastHovered:
                events.SetSelectedGameObject(_lastHovered);
                break;
            case MenuFocus.First:
                _layout.SelectFirst();
                break;
        }
    }

    private bool IsNavigable(GameObject target) => target != null && target.activeInHierarchy &&
        target.TryGetComponent(out Selectable selectable) && selectable.IsInteractable() && _navigation.Contains(selectable);

    private static bool PressedNavigationKey() =>
        Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.DownArrow) ||
        Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.RightArrow) ||
        Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.Return) ||
        Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space);

    private void BuildLayout(MenuStyle style, MenuSide side)
    {
        using var timing = new UiTiming("title layout build");
        var menu = GetComponent<MainMenu>();
        Transform canvas = transform.parent;
        var left = transform.Find("LeftPanel") as RectTransform;
        var container = left != null ? left.Find("Container") as RectTransform : null;
        var buttons = container != null ? container.Find("MenuButtonsPanel") as RectTransform : null;
        var quit = left != null ? left.Find("ExitButton")?.GetComponent<Button>() : null;
        var missions = Missions?.GetValue(menu) as Button;
        var name = left != null ? left.Find("playerNameInput")?.GetComponent<TMPro.TMP_InputField>() : null;
        var logo = transform.Find("NewLogo") as RectTransform;
        var news = canvas != null ? canvas.Find("NewsPanel") as RectTransform : null;
        var tips = canvas != null ? canvas.Find("HintPanel") as RectTransform : null;
        var version = news != null ? news.Find("VersionNumber")?.GetComponent<Text>() : null;
        if (left == null || buttons == null || quit == null || missions == null || name == null
            || logo == null || version == null || tips == null || _overlay == null)
            throw new InvalidOperationException("The stock title menu hierarchy was not found.");

        Canvas.ForceUpdateCanvases();
        _snapshot = new MenuSnapshot();
        _snapshot.CaptureTree(left);
        _snapshot.CaptureTree(logo);
        _snapshot.CaptureTree(news);
        _snapshot.CaptureTree(tips);
        _snapshot.Seal();
        _layout = new TitleMenuLayout(_snapshot, style, side, left, container, buttons, quit, missions, name, logo);
        // Keep the stock news panel clear of the horizontal hit areas when it is shown.
        float newsBottom = _layout.IsBar ? BottomBar.Height + 10f : 22f;
        _panels = new TitleMenuPanels(_snapshot, logo, news, tips, version, new Vector2(SideRail.Width + 22f, newsBottom), _layout);
        _layout.RefreshRows();
        _layout.ValidateGeometry(logo);
        ThemeManager.ThemeGroupChanged.AddListener(this, OnThemeChanged);
    }

    private void FindModals(MainMenu menu)
    {
        foreach (string field in ModalFields)
        {
            object value = AccessTools.Field(typeof(MainMenu), field)?.GetValue(menu);
            if (value is GameObject panel) _modals.Add(panel);
            else if (value is Component component) _modals.Add(component.gameObject);
        }
        var quit = transform.Find("LeftPanel/ExitButton")?.GetComponent<Button>();
        if (quit != null)
            for (int i = 0; i < quit.onClick.GetPersistentEventCount(); i++)
                if (quit.onClick.GetPersistentMethodName(i) == "SetActive" &&
                    quit.onClick.GetPersistentTarget(i) is GameObject confirm)
                    _modals.Add(confirm);
        var confirmPanel = transform.parent?.Find("ConfirmLeave");
        if (confirmPanel != null && !_modals.Contains(confirmPanel.gameObject)) _modals.Add(confirmPanel.gameObject);
    }

    private void RestoreLayout(bool captureLateRows = false)
    {
        using var timing = new UiTiming("title layout restore");
        if (captureLateRows) _layout?.RefreshRows(); // Capture buttons injected since the last update.
        ThemeManager.ThemeGroupChanged.RemoveListener(this);
        var events = EventSystem.current;
        if (events != null && (_snapshot?.Owns(events.currentSelectedGameObject) == true ||
            OwnsFocus(events.currentSelectedGameObject)))
            events.SetSelectedGameObject(null);

        _panels?.Close();
        _snapshot?.Restore();
        _layout?.RestoreLateSaves();
        _snapshot = null;
        _layout = null;
        _panels = null;
        _built = null;
        _navigation.Clear();
        _barStart = _barEnd = 0;
        _lastBarItem = null;
        _navigationDirty = true;
        _blocked = false;
        _lastHovered = null;
        _lastAccent = null;
        _themeChanged = false;
    }

    private void OnDestroy()
    {
        ThemeManager.ThemeGroupChanged.RemoveListener(this);
        _snapshot?.ReleaseAssets();
    }

    private void OnThemeChanged() => _themeChanged = true;

    private void RefreshAccent()
    {
        MenuAccent choice = MenuSettings.Accent.Value;
        if (_lastAccent == choice && (choice != MenuAccent.HudColour || !_themeChanged)) return;
        _lastAccent = choice;
        _themeChanged = false;
        Color accent = MenuSettings.ResolveAccent(choice);
        _layout.SetAccent(accent);
        _panels.SetAccent(accent);
    }

    private GameObject FindOpenModal()
    {
        if (_overlay != null)
            for (int i = 0; i < _overlay.childCount; i++)
            {
                GameObject overlay = _overlay.GetChild(i).gameObject;
                if (overlay.activeInHierarchy) return overlay;
            }
        foreach (GameObject modal in _modals)
            if (modal != null && modal.activeInHierarchy) return modal;
        return null;
    }

    private bool OwnsFocus(GameObject selected) => selected != null &&
        (_layout?.OwnsFocus(selected.transform) == true || _panels?.OwnsFocus(selected.transform) == true);

    private void RebuildNavigation()
    {
        _navigation.Clear();
        _layout.AddNavigation(_navigation);
        _barEnd = _navigation.Count;
        _barStart = _barEnd > 0 && _navigation[0] == _layout.Pilot ? 1 : 0;
        _panels.AddNavigation(_navigation);
        for (int i = 0; i < _navigation.Count; i++)
        {
            // Hidden panels and unavailable buttons stay out of this chain.
            var links = new Navigation { mode = Navigation.Mode.Explicit };
            links.selectOnUp = _navigation[MenuLayout.NavigationIndex(i, _navigation.Count, backwards: true)];
            links.selectOnDown = _navigation[MenuLayout.NavigationIndex(i, _navigation.Count, backwards: false)];
            links.selectOnLeft = _navigation[MenuLayout.NavigationIndex(i, _navigation.Count, true, _layout.Mirrored)];
            links.selectOnRight = _navigation[MenuLayout.NavigationIndex(i, _navigation.Count, false, _layout.Mirrored)];
            _navigation[i].navigation = links;
        }
        if (_layout.IsBar) LinkBottomNavigation();
    }

    private void LinkBottomNavigation()
    {
        if (_barStart >= _barEnd) return;
        Selectable version = _panels.Version;
        for (int i = _barStart; i < _barEnd; i++)
        {
            var nav = _navigation[i].navigation;
            int left = MenuLayout.BarNeighbor(i, _barStart, _barEnd, true, _layout.Mirrored);
            int right = MenuLayout.BarNeighbor(i, _barStart, _barEnd, false, _layout.Mirrored);
            nav.selectOnLeft = left >= 0 ? _navigation[left] : version ?? nav.selectOnLeft;
            nav.selectOnRight = right >= 0 ? _navigation[right] : version ?? nav.selectOnRight;
            if (version != null) nav.selectOnUp = version;
            _navigation[i].navigation = nav;
        }
        if (version == null) return;

        var links = version.navigation;
        links.selectOnLeft = _navigation[_layout.Mirrored ? _barStart : _barEnd - 1];
        links.selectOnRight = _navigation[_layout.Mirrored ? _barEnd - 1 : _barStart];
        if (_panels.FirstCompactLink is Button first) links.selectOnUp = first;
        else if (_barStart > 0) links.selectOnUp = _layout.Pilot;
        // A row may have gone away while focus was in the popup.
        int last = _navigation.IndexOf(_lastBarItem);
        if (last < _barStart || last >= _barEnd) _lastBarItem = _navigation[_barStart];
        links.selectOnDown = _lastBarItem;
        version.navigation = links;
    }

    private void RememberBarItem(GameObject selected)
    {
        if (_lastBarItem != null && _lastBarItem.gameObject == selected) return;
        for (int i = _barStart; i < _barEnd; i++)
        {
            Selectable item = _navigation[i];
            if (item == null || item.gameObject != selected) continue;
            _lastBarItem = item;
            var version = _panels.Version;
            if (version != null)
            {
                var nav = version.navigation;
                nav.selectOnDown = item;
                version.navigation = nav;
            }
            return;
        }
    }

    internal static void Place(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 at, Vector2 size, bool mirrored = false)
    {
        anchor.x = MenuLayout.AnchorX(anchor.x, mirrored);
        pivot.x = MenuLayout.AnchorX(pivot.x, mirrored);
        at.x = MenuLayout.OffsetX(at.x, mirrored);
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = pivot;
        rect.anchoredPosition = at;
        rect.sizeDelta = size;
    }
}
