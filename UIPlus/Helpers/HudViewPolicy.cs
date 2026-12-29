namespace UIPlus.Helpers;

internal enum HudCameraView { Other, Chase, Orbit, Cockpit, HudView }

public enum NativeCockpitHud { Game3D, Flat }

internal static class HudViewPolicy
{
    // The preference is the NativeCockpitHud setting. Null leaves the current renderer alone.
    // A custom style switched off in the cockpit leaves that view to the game, like Native.
    internal static NativeCockpitHud? DesiredMode(HudStyle style, HudCameraView view,
        bool chase, bool orbit, bool cockpit, bool hudView, NativeCockpitHud preference)
    {
        if (style != HudStyle.Native) return view == HudCameraView.Cockpit && !cockpit ? preference : NativeCockpitHud.Flat;
        if (!Shows(view, chase, orbit, cockpit, hudView)) return null;
        return view == HudCameraView.Cockpit ? preference : NativeCockpitHud.Flat;
    }

    // The game's weapon setting (0 HMD, 1 corner, 2 none), as its flat HUD should read it.
    internal static int FlatWeapons(int setting, bool nativeFlat) => nativeFlat && setting == 0 ? 1 : setting;

    // The map renderer may be disabled during a view switch or by another minimap mod.
    // Its laid-out rectangle still locates the scope while the HUD anchor is showing.
    internal static bool HasRwrMapLayout(bool mapEnabled, bool anchorShowing, bool maximized, float width, float height) =>
        mapEnabled && anchorShowing && !maximized && width > 10f && height > 10f;

    internal static bool HoldsCustomLayout(bool enabled, bool customStyle, bool viewShowing, bool maximized, bool hidden) =>
        enabled && customStyle && viewShowing && !maximized && !hidden;

    internal static bool HideLegacyCanvases(bool hudHidden, bool stockHudView, bool gameUiHidden, bool legacyRequired) =>
        (hudHidden && !stockHudView) || (gameUiHidden && legacyRequired);

    internal static HudCameraView Resolve(HudCameraView stockView, bool hudViewShowing) =>
        hudViewShowing ? HudCameraView.HudView : stockView;

    internal static bool Shows(HudCameraView view, bool chase, bool orbit, bool cockpit, bool hudView) => view switch
    {
        HudCameraView.Chase => chase,
        HudCameraView.Orbit => orbit,
        HudCameraView.Cockpit => cockpit,
        HudCameraView.HudView => hudView,
        _ => false,
    };

    internal static bool AttachesToCamera(HudCameraView view, bool chase, bool hudView) => view switch
    {
        HudCameraView.Chase => chase,
        HudCameraView.HudView => hudView,
        _ => false,
    };
}
