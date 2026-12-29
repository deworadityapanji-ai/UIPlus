using UIPlus.Missiles;
using UnityEngine;
using UIPlus.Patches;

namespace UIPlus.Helpers;

// CameraStateManager runs at order 2. Finish after it, CombatHUD and other camera/HUD LateUpdates
// (including mods which defer target selection there), and after ArcadeCam's own updater (10000),
// which prepares the weapon camera the targeting screen checks.
[DefaultExecutionOrder(10001)]
internal sealed class ChaseHudUpdater : MonoBehaviour
{
    private void OnEnable()
    {
        // Register after the stock uGUI layout pass. Several canvases can render in one frame.
        UnityEngine.UI.CanvasUpdateRegistry.IsRebuildingLayout();
        Canvas.willRenderCanvases += HudPresentation.Reapply;
        Canvas.willRenderCanvases += ArcadeHud.SyncTacticalMapFrame;
        Canvas.willRenderCanvases += HudBootAnimation.RenderFrame;
        HudSwitchFrames.Initialize(this);
    }

    private void OnDisable()
    {
        Canvas.willRenderCanvases -= HudPresentation.Reapply;
        Canvas.willRenderCanvases -= ArcadeHud.SyncTacticalMapFrame;
        Canvas.willRenderCanvases -= HudBootAnimation.RenderFrame;
        HudBootAnimation.Cancel();
        HudSwitchFrames.Dispose();
        HudPresentation.Clear();
    }

    private bool _missilesFailed;   // reported once

    private void LateUpdate()
    {
        HudBootAnimation.RestoreFrame();
        LegacyHudMode.Tick();
        CameraStateManager cam = SceneSingleton<CameraStateManager>.i;
        bool attach = Plugin.IsActive && HudViews.CameraAttached(cam) && !DynamicMap.mapMaximized;
        bool hudView = attach && HudViews.IsHudView(cam);
        ChaseHud.UpdateHudViewOverrides(hudView);
        if (attach)
            HudElements.AttachToCamera(cam, hudView);
        else
            HudElements.RestoreAttachments();
        HudElementPositions.Tick(cam);
        // Before the custom HUD, which centres the minimap using the zoomed scale.
        bool stockHud = HudViews.HudViewSuppressed(cam);
        MinimapZoom.Tick(stockHud);
        ArcadeHud.Tick(cam);
        RwrCompat.Tick(HudViews.Showing(cam) && !DynamicMap.mapMaximized, ArcadeHud.RwrOnMap, ArcadeHud.HudColour);
        // The custom styles show speed, altitude and heading themselves.
        HudElements.FadeHelmet(ArcadeHud.NativeInstrumentsHidden && !DynamicMap.mapMaximized);
        HudDiagnostics.Tick();
        TargetingScreenOverlay.Tick(cam);
        MissileIndicatorsCompat.Tick(HudElementPositions.Style.Value, !stockHud && Plugin.MatchMissileIndicators.Value);
        TargetDiamond.Tick();
        try { MissileIndicators.Tick(HudElementPositions.Style.Value); }
        catch (System.Exception e)
        {
            if (!_missilesFailed) Plugin.Logger.LogWarning($"Missile indicators: {e}");
            _missilesFailed = true;
            MissileIndicators.Reset();
        }
        HudShadow.Tick(ArcadeHud.Root);
        HudHide.Apply(stockHud);   // last: everything else has had its say this frame
        DiamondHoverLabel.Tick();
        HudPresentation.Capture();
        try { HudBootAnimation.Tick(cam); }
        catch (System.Exception e)
        {
            HudBootAnimation.Cancel();
            Plugin.Logger.LogWarning("HUD boot cancelled: " + e.Message);
        }
        HudSwitchFrames.AfterLayout();
    }

    private void OnDestroy()
    {
        HudPresentation.Clear();
        ChaseHud.UpdateHudViewOverrides(false);
        HudElementPositions.Restore();
        TargetDiamond.Restore();
        MissileIndicators.Reset();
        HudShadow.Restore();
        ArcadeHud.Dispose();
        NoAutopilotCompat.SetHidden(false);
        RwrCompat.Dispose();
        MissileIndicatorsCompat.Dispose();
        HudElements.FadeHelmet(false);
        HudElements.Dispose();
        TargetingScreenOverlay.Dispose();
        DiamondHoverLabel.Dispose();
    }
}
