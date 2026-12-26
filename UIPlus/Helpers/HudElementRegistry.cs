#nullable enable annotations

namespace UIPlus.Helpers;

// Dashboard was called Minimal; saved configs saying "Minimal" are carried over on load.
public enum HudStyle { Native, Arcade, Wingman, Dashboard, Thunder, Analog, Tactical }

// Plus (the game's own HUD with additions) is kept in the code but left out of the style list
// until it is ready; its value follows the listed ones. A saved "Plus" loads as Native.
internal static class HudStyles
{
    internal const HudStyle Plus = (HudStyle)50;
}

internal static partial class HudElementPositions
{
    internal const int Map = 1, Weapon = 2, LeftInstruments = 3, RightInstruments = 4,
        Compass = 5, Damage = 6, Waterline = 7, SpeedBlock = 8, AltBlock = 9, WeaponList = 10, StatusRow = 11, VectorGauges = 12, Caution = 13, PullUp = 14, Rwr = 15, Subtitle = 16, Banner = 17, Bars = 18, Strip = 19, TopBar = 20, DataBlock = 21, Ring = 22, TargetScreen = 23, KillFeed = 24, RwrAlerts = 25, FuelTape = 26, ThrottleTape = 27, WeaponWheel = 28, MissileArcs = 29,
        AnalogEngine = 30, AnalogAirspeed = 31, AnalogAttitude = 32, AnalogAltimeter = 33, AnalogClimb = 34, AnalogHeading = 35, AnalogGMeter = 36, AnalogAoa = 37, AnalogStores = 38,
        TacticalCounters = 39, TacticalObjectives = 40, TacticalEvent = 41, TacticalTarget = 42, ChatLog = 43, LargeRange = 44, Count = 45;
}

internal static partial class ElementLooks
{
    internal struct Look
    {
        public float Scale;
        public float Rotation;
        public bool Hidden;
        public int Skin;
        public bool IsDefault => !Hidden && Skin == 0 && Rotation == 0f && UnityEngine.Mathf.Approximately(Scale, 1f);
    }

    internal static Look Default => new() { Scale = 1f };

    /// <summary>
    /// An element from another style that this style can show as an extra: off until added in the
    /// editor (Arcade's fuel and throttle tapes outside Arcade).
    /// </summary>
    internal static bool IsExtra(HudStyle style, int id) =>
        (id == HudElementPositions.LargeRange && style != HudStyles.Plus) ||
        (id >= HudElementPositions.TacticalCounters && id <= HudElementPositions.TacticalTarget && TacticalPartsIn(style)) ||
        ((id == HudElementPositions.FuelTape || id == HudElementPositions.ThrottleTape) && style != HudStyle.Arcade)
        || (id == HudElementPositions.WeaponWheel)
        || (id == HudElementPositions.MissileArcs && style != HudStyle.Arcade)
        || (id == HudElementPositions.Bars && style != HudStyle.Wingman && style != HudStyle.Native && style != HudStyles.Plus)
        || ((id == HudElementPositions.DataBlock || id == HudElementPositions.TopBar)
            && style != HudStyle.Thunder && style != HudStyle.Native && style != HudStyles.Plus);


    internal static Look DefaultFor(HudStyle style, int id) => new() { Scale = 1f, Rotation = 0f, Skin = 0, Hidden = IsExtra(style, id) && !(style == HudStyle.Tactical && (id == HudElementPositions.DataBlock || id == HudElementPositions.TopBar)) };

    // ---- skins: other looks an element can take; the first is always the style's own ----

    internal static float ReadoutTilt(bool slant, bool left) => slant ? (left ? 7f : -7f) : 0f;

    internal static float FeedTime(bool always, bool messages, float now) =>
        always && messages ? float.NegativeInfinity : now;

    private static readonly string[] RangeSkins = { "Bar", "Text only" };
    private static readonly string[] PanelSkins = { "Panel", "Dials only" };
    private static readonly string[] AttitudeSkins = { "Outside-in", "Inside-out (Western)" };
    internal const int TacticalCompassSkin = 1, TacticalMapSkin = 4, TacticalBlockSkin = 3;
    internal static bool TacticalPartsIn(HudStyle style) => style is HudStyle.Arcade or HudStyle.Wingman or HudStyle.Dashboard or HudStyle.Thunder or HudStyle.Analog;
    internal static bool TacticalBlocksIn(HudStyle style) => style is HudStyle.Arcade or HudStyle.Wingman;

    private static readonly string[] CompassSkins = { "Style default", "Tactical" };
    private static readonly string[] MapSkins = { "Style default", "Game corner art", "Plain box", "Instrument screen", "Tactical brackets" };
    private static readonly string[] WithoutTacticalMap = MapSkins[..TacticalMapSkin];
    private static readonly string[] BannerSkins = { "Style default", "Panel", "Outline", "Cut-out" };
    private static readonly string[] AlertSkins = { "Style default", "One row", "2x2 grid" };
    private static readonly string[] ReadoutSkins = { "Style default", "Arcade box", "Wingman", "Tactical" };
    private static readonly string[] WithoutTacticalReadout = ReadoutSkins[..TacticalBlockSkin];
    private static readonly string[] AlignSkins = { "Left", "Centre", "Right" };
    private static readonly string[] ListSkins = { "Style default", "Arcade list", "Wingman cluster", "Tactical" };
    private static readonly string[] WithoutTacticalList = ListSkins[..TacticalBlockSkin];
    private static readonly string[] WheelSkins = { "Game radial menu", "Wingman star" };

    private static readonly string[] FeedSkins = { "Style default", "Left", "Centre", "Right" };
    private static readonly string[] DamageSkins = { "Style default", "Silhouette", "Arcade (with weapons)", "Native" };
    private static readonly string[] TargetSkins = { "Style default", "Corner brackets", "Box", "Feed only" };

    /// <summary>The skin names for an element, or null if it has only its style's look.</summary>
    internal static string[]? Skins(HudStyle style, int id) => id switch
    {
        HudElementPositions.LargeRange => RangeSkins,
        HudElementPositions.Strip when style == HudStyle.Analog => PanelSkins,
        HudElementPositions.AnalogAttitude => AttitudeSkins,
        HudElementPositions.Compass when TacticalPartsIn(style) => CompassSkins,
        HudElementPositions.Map => TacticalPartsIn(style) ? MapSkins : WithoutTacticalMap,
        HudElementPositions.Banner => BannerSkins,
        HudElementPositions.RwrAlerts => AlertSkins,
        HudElementPositions.SpeedBlock or HudElementPositions.AltBlock => TacticalBlocksIn(style) ? ReadoutSkins : WithoutTacticalReadout,
        HudElementPositions.DataBlock => AlignSkins,
        HudElementPositions.KillFeed => FeedSkins,
        HudElementPositions.WeaponList => TacticalBlocksIn(style) ? ListSkins : WithoutTacticalList,
        HudElementPositions.WeaponWheel => WheelSkins,
        HudElementPositions.Damage => DamageSkins,
        HudElementPositions.TargetScreen => TargetSkins,
        _ => null,
    };
}
