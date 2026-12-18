namespace UIPlus.Helpers;

internal enum HudCameraView { Other, Chase, Orbit, Cockpit, HudView }

internal static class HudViewPolicy
{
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
