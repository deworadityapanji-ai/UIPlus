using UnityEngine;
using UnityEngine.UI;

namespace UIPlus.Helpers;

internal static partial class ArcadeHud
{
    private static readonly Vector2 TacticalBannerBase = new(0f, 192f);
    private static readonly Vector2 TacticalTopBarBase = new(0f, -105f);
    private static bool _builtTacticalCompass, _builtTacticalMap;

    private static bool TacticalCompassVisible =>
        _tacticalCompass != null && !ElementLooks.Get(HudElementPositions.Compass).Hidden;

    private static (Vector2 Corner, Vector2 Position) TacticalCounterPlacement => _builtStyle switch
    {
        HudStyle.Arcade => (Vector2.one, new Vector2(-402f, -172f)), // Inboard of the targeting screen.
        HudStyle.Wingman => (Vector2.one, new Vector2(-28f, -224f)), // Between the silhouette and the feed.
        HudStyle.Thunder => (TacticalTopLeft, new Vector2(486f, -172f)), // Beside the data block.
        _ => (TacticalTopLeft, new Vector2(28f, -172f)), // Dashboard and Analog keep the instruments below.
    };

    internal static bool TacticalCompassSelected => HudElementPositions.Style?.Value is HudStyle style &&
        (style == HudStyle.Tactical || ElementLooks.TacticalPartsIn(style) &&
            ElementLooks.SkinOf(HudElementPositions.Compass) == ElementLooks.TacticalCompassSkin);

    private static bool TacticalMapSelected => HudElementPositions.Style?.Value is HudStyle style &&
        (style == HudStyle.Tactical || ElementLooks.TacticalPartsIn(style) &&
            ElementLooks.SkinOf(HudElementPositions.Map) == ElementLooks.TacticalMapSkin);

    private static bool TacticalBannerEnabled => TacticalSelected || Plugin.IsActive &&
        HudElementPositions.Style?.Value is HudStyle style && ElementLooks.IsExtra(style, HudElementPositions.TacticalEvent)
        && !ElementLooks.Get(HudElementPositions.TacticalEvent).Hidden;

    private static void BuildTacticalParts()
    {
        _tacticalNext = 0f;
        if (_builtTacticalCompass)
        {
            _tacticalAirbases = Object.FindObjectsByType<Airbase>(FindObjectsSortMode.None);
            BuildTacticalCompass();
            _tacticalFunds = TacticalLabel("Funds", _tacticalCompass, 13f, 0f, -82f,
                TacticalLayout.TapeWidth, 22f, alignment: TMPro.TextAlignmentOptions.Center);
            _tacticalFunds.fontStyle = TMPro.FontStyles.Normal;
            _tacticalFunds.gameObject.SetActive(false);
        }
        if (_builtTacticalMap) BuildTacticalMapFrame();
        BuildTacticalTarget();
        BuildTacticalObjectives();
        BuildTacticalEvents();
    }

    private static void RefreshTacticalParts(Aircraft aircraft)
    {
        bool refreshMission = Time.unscaledTime >= _tacticalNext;
        if (_builtTacticalCompass || !ElementLooks.Get(HudElementPositions.TacticalTarget).Hidden)
            RefreshTacticalTarget(aircraft, refreshMission);
        if (!refreshMission) return;
        _tacticalNext = Time.unscaledTime + 0.5f;
        if (!ElementLooks.Get(HudElementPositions.TacticalObjectives).Hidden)
            RefreshTacticalObjectives(aircraft);
        if (!_minimal && !_thunder && _builtListSkin == ElementLooks.TacticalBlockSkin)
            RefreshTacticalBindings();
    }

    private static void PlaceTacticalParts(float unit)
    {
        if (_builtTacticalMap) _tacticalMapUnit = unit;
        PlaceTacticalObjectives(new Vector2(28f, -365f), 300f, unit);
        Offset(_tacticalCounters, HudElementPositions.TacticalCounters, TacticalCounterPlacement.Position, unit);
        if (_tacticalBannerRect.gameObject.activeSelf)
            Offset(_tacticalBannerRect, HudElementPositions.TacticalEvent, _tacticalBannerRect.anchoredPosition, unit);
        Offset(TacticalExtraRect(HudElementPositions.TacticalTarget), HudElementPositions.TacticalTarget, Vector2.zero, unit);
    }

    private static RectTransform TacticalExtraRect(int id) => id switch
    {
        HudElementPositions.TacticalCounters => _tacticalCounters,
        HudElementPositions.TacticalObjectives => _tacticalObjectiveBlock,
        HudElementPositions.TacticalEvent => _tacticalBannerRect,
        HudElementPositions.TacticalTarget => _tacticalTarget != null ? (RectTransform)_tacticalTarget.transform.parent : null,
        _ => null,
    };

    private static bool TacticalSkinnedMapRect(out Rect rect, out float angle)
    {
        rect = default;
        angle = 0f;
        var map = SceneSingleton<DynamicMap>.i;
        if (map == null || !map.gameObject.activeInHierarchy || HudElementPositions.NuclearMinimapHidesMap ||
            ElementLooks.Get(HudElementPositions.Map).Hidden) return false;
        var transform = (RectTransform)map.transform;
        Rect bounds = transform.rect;
        var clip = map.GetComponent<RectMask2D>();
        if (clip != null && clip.enabled)
        {
            Vector4 pad = clip.padding;
            bounds = UnityEngine.Rect.MinMaxRect(bounds.xMin + pad.x, bounds.yMin + pad.y, bounds.xMax - pad.z, bounds.yMax - pad.w);
        }
        angle = transform.eulerAngles.z;
        rect = new Rect(transform.TransformPoint(bounds.min),
            new Vector2(transform.TransformVector(Vector3.right * bounds.width).magnitude,
                        transform.TransformVector(Vector3.up * bounds.height).magnitude));
        return rect.width > 10f;
    }
}
