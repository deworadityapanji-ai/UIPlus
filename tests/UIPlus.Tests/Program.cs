using UnityEngine;
using UIPlus.Hangar;
using UIPlus.Helpers;
using UIPlus.Menu;
using UIPlus.Voices;

int checks = 0, failures = 0;

Expect(HudElementPositions.TacticalTarget == 42 && HudElementPositions.ChatLog == 43 &&
    HudElementPositions.LargeRange == 44 && HudElementPositions.Count == 45, true, "Appended layout ids");
Expect(ElementLooks.ReadoutTilt(false, true) == 0 && ElementLooks.ReadoutTilt(false, false) == 0, true, "Upright readouts");
Expect(ElementLooks.ReadoutTilt(true, true) == 7 && ElementLooks.ReadoutTilt(true, false) == -7, true, "Slanted readouts");
Expect(float.IsNegativeInfinity(ElementLooks.FeedTime(true, true, 10)), true, "Retain messages");
Expect(ElementLooks.FeedTime(true, false, 10) == 10 && ElementLooks.FeedTime(false, true, 10) == 10,
    true, "Kill and Auto clocks advance");

HudStyle[] tacticalPartStyles = { HudStyle.Arcade, HudStyle.Wingman, HudStyle.Dashboard, HudStyle.Thunder, HudStyle.Analog };
int[] tacticalExtras = { HudElementPositions.TacticalCounters, HudElementPositions.TacticalObjectives,
    HudElementPositions.TacticalEvent, HudElementPositions.TacticalTarget };
foreach (HudStyle style in System.Enum.GetValues<HudStyle>())
{
    Expect(ElementLooks.IsExtra(style, HudElementPositions.LargeRange), true, $"{style} large range extra");
    Expect(ElementLooks.DefaultFor(style, HudElementPositions.LargeRange).Hidden, true, $"{style} range default");
    Expect(ElementLooks.Skins(style, HudElementPositions.LargeRange) is ["Bar", "Text only"], true, $"{style} range skins");
    Expect(ElementLooks.IsExtra(style, HudElementPositions.ChatLog), false, $"{style} chat is standard");
    bool hasParts = System.Array.IndexOf(tacticalPartStyles, style) >= 0;
    bool hasBlocks = style is HudStyle.Arcade or HudStyle.Wingman;
    Expect(ElementLooks.Skins(style, HudElementPositions.Compass)?[ElementLooks.TacticalCompassSkin] == "Tactical",
        hasParts, $"{style} Tactical compass registration");
    var mapSkins = ElementLooks.Skins(style, HudElementPositions.Map);
    Expect(System.Array.IndexOf(mapSkins!, "Tactical brackets") == ElementLooks.TacticalMapSkin,
        hasParts, $"{style} Tactical map registration");
    foreach (int id in new[] { HudElementPositions.WeaponList, HudElementPositions.SpeedBlock, HudElementPositions.AltBlock })
    {
        Expect(System.Array.IndexOf(ElementLooks.Skins(style, id)!, "Tactical") == ElementLooks.TacticalBlockSkin,
            hasBlocks, $"{style} Tactical skin registration for {id}");
        Expect(ElementLooks.DefaultFor(style, id).Skin == 0, true, $"{style} keeps its default skin for {id}");
    }
    foreach (int id in tacticalExtras)
    {
        Expect(ElementLooks.IsExtra(style, id), hasParts, $"{style} Tactical extra registration for {id}");
        var extra = ElementLooks.DefaultFor(style, id);
        Expect(extra.Hidden, hasParts, $"{style} Tactical extra visibility for {id}");
        Near(extra.Scale, 1f, $"{style} Tactical extra scale for {id}");
    }
}

var positiveAoa = AoaReadout.Read(-20f, 20f, 30f, 10f, 15f)!.Value;
Near(positiveAoa.Degrees, 45f, "Downward cockpit-local velocity gives positive AoA");
Expect(positiveAoa.Stalling, true, "AoA above the configured horn threshold stalls");
var negativeAoa = AoaReadout.Read(20f, 20f, 30f, 10f, 15f)!.Value;
Near(negativeAoa.Degrees, -45f, "Upward cockpit-local velocity gives negative AoA");
Expect(negativeAoa.Stalling, false, "Negative AoA stays below the horn threshold");
Expect(AoaReadout.Read(-20f, 20f, 10f, 10f, 15f).HasValue, false, "AoA is hidden at the minimum speed");
Expect(AoaReadout.Read(-20f, 20f, 9f, 10f, 15f).HasValue, false, "AoA is hidden below the minimum speed");
Expect(AoaReadout.Read(-20f, 20f, 30f, 10f, positiveAoa.Degrees)!.Value.Stalling, false,
    "Stall requires strictly exceeding the configured angle");
Near(AoaReadout.GradientPosition(-5f, 20f), 0f, "Negative AoA uses the clear end of the stock gradient");
Near(AoaReadout.GradientPosition(15f, 20f), 0.75f, "Configured gradient maximum determines the warning position");
Near(AoaReadout.GradientPosition(25f, 20f), 1f, "AoA above the gradient maximum uses the alert end");
Near(AoaReadout.GradientPosition(7.5f, 0f), 0.5f, "An unset gradient maximum uses the common stock maximum");
Expect(AoaReadout.Format(12.25f) == 12.25f.ToString("F1") + "\u00b0", true, "AoA uses one decimal and the degree sign");

Expect(GearTagRule.Read(GearTagPosition.Retracted, 150f, 140f, 0f, 1f) == (GearTag.Hidden, false),
    true, "Retracted gear hides both tags even with brake input");
Expect(GearTagRule.Read(GearTagPosition.Moving, 150f, 140f, 0f, 1f) == (GearTag.InTransit, false),
    true, "Moving gear reports transit and suppresses BRAKE");
Expect(GearTagRule.Read(GearTagPosition.Other, 0f, 140f, 0f, 1f) == (GearTag.Down, false),
    true, "Other gear states show GEAR without BRAKE");
Expect(GearTagRule.Read(GearTagPosition.Extended, 140f, 140f, 0f, 0f) == (GearTag.Down, false),
    true, "Gear down at the limit stays normal");
Expect(GearTagRule.Read(GearTagPosition.Extended, 141f, 140f, 0f, 0.021f) == (GearTag.Overspeed, true),
    true, "Gear overspeed and brake input can show together");
Expect(GearTagRule.Read(GearTagPosition.Extended, 0.9f, 140f, 0.09f, 0f) == (GearTag.Down, true),
    true, "Slow idle with gear down shows BRAKE");
Expect(GearTagRule.Read(GearTagPosition.Extended, 1f, 140f, 0.09f, 0.02f) == (GearTag.Down, false),
    true, "BRAKE uses strict speed and input thresholds");
Expect(GearTagRule.Read(GearTagPosition.Extended, 0.9f, 140f, 0.1f, 0f) == (GearTag.Down, false),
    true, "BRAKE uses a strict idle throttle threshold");

Near(HudBootMath.ClockwiseAngle(-1, 0), 0, "Boot order begins on the left, matching vanilla offset");
Near(HudBootMath.ClockwiseAngle(0, 1), MathF.PI / 2, "Boot order proceeds clockwise through top");
Near(HudBootMath.ClockwiseAngle(1, 0), MathF.PI, "Boot order reaches right");
Near(HudBootMath.ClockwiseAngle(0, -1), MathF.PI * 1.5f, "Boot order ends through bottom");
Near(HudBootMath.Duration(5), 3.8f, "Boot duration includes instruments and hold");
Near(HudBootMath.Duration(0), 2.8f, "Empty boot has finite duration");
Near(HudBootMath.Speed(HudBootMode.Quick), 2, "Quick halves elapsed duration");
Near(HudBootMath.Ease(-1), 0, "Boot easing clamps below zero");
Near(HudBootMath.Ease(2), 1, "Boot easing clamps above one");
foreach (var point in new[] { (0f, HudBootStage.Delay), (0.51f, HudBootStage.Ladder),
    (1.11f, HudBootStage.Tape), (1.71f, HudBootStage.Index), (2.11f, HudBootStage.Screen),
    (2.56f, HudBootStage.Instruments), (3.56f, HudBootStage.Hold), (3.81f, HudBootStage.Complete) })
    Expect(HudBootMath.Stage(point.Item1, 5, out _, out _) == point.Item2, true, "Boot stage follows vanilla order");
var bootStage = HudBootMath.Stage(2.85f, 5, out float bootProgress, out int bootInstrument);
Expect(bootStage == HudBootStage.Instruments && bootInstrument == 1, true, "Boot advances instrument every 0.2 seconds");
Near(bootProgress, 0.5f, "Boot instrument fractional progress");
Near(HudBootMath.Reveal(bootStage, bootProgress, bootInstrument, HudBootStage.Instruments, 0), 1, "Boot completed instrument stays visible");
Near(HudBootMath.Reveal(bootStage, bootProgress, bootInstrument, HudBootStage.Instruments, 2), 0, "Boot future instrument stays hidden");
Near(HudBootMath.Reveal(HudBootStage.Tape, 0.5f, -1, HudBootStage.Ladder, 0), 1, "Boot ladder stays unfolded during tape");
Expect(HudBootMath.Stage(3.5f, 0, out _, out _) == HudBootStage.Complete, true, "Boot skips zero instrument stage");
for (int count = 0; count <= 50; count++)
{
    float duration = HudBootMath.Duration(count);
    Expect(HudBootMath.Stage(duration + 0.0001f, count, out _, out _) == HudBootStage.Complete, true, "Boot finishes after computed duration for every group count");
    Expect(HudBootMath.Stage(duration - 0.01f, count, out _, out _) == HudBootStage.Hold, true, "Boot holds the completed HUD before hiding the bar");
    Near(HudBootMath.Reveal(HudBootStage.Complete, 1, count, HudBootStage.Instruments, count), 1, "Boot completion reveals every instrument");
}

Near(TacticalLayout.FirstTick(359.8f), 295, "Tactical tape starts on a five-degree boundary");
Near(TacticalLayout.TickX(360, 359.75f), 281.25f, "Tactical north tick moves continuously into the notch");
Near(TacticalLayout.TickX(365, 359.8f) - TacticalLayout.TickX(360, 359.8f), 25, "Tactical minor ticks have even spacing");
Near(TacticalLayout.TickX(0, 0.25f), 278.75f, "Tactical north tick moves continuously out of the notch");
Expect(TacticalLayout.TickLabel(360) == "N" && TacticalLayout.TickLabel(-45) == "NW", true, "Tactical cardinal labels wrap");
Expect(TacticalLayout.TickLabel(15) == "015" && TacticalLayout.TickLabel(20) == "", true, "Tactical labels appear on major ticks");
Expect(TacticalLayout.ShowObjective(true, false, true), true, "Tactical shows a visible own-faction map objective");
Expect(TacticalLayout.ShowObjective(false, false, true), false, "Tactical hides objectives without positions");
Expect(TacticalLayout.ShowObjective(true, true, true), false, "Tactical hides hidden objectives");
Expect(TacticalLayout.ShowObjective(true, false, false), false, "Tactical hides other factions' objectives");
Expect(TacticalLayout.ObjectivePercent(0.567f) == "57%", true, "Tactical objective percentage rounds to a whole percent");
Expect(TacticalLayout.ObjectivePercent(1.2f) == "100%" && TacticalLayout.ObjectivePercent(float.NaN) == "0%", true, "Tactical objective percentage bounds invalid progress");

var banner = new TacticalBanner();
Expect(banner.Sample(0f, out _, out _), false, "Tactical banner starts empty");
banner.Replace("Target destroyed", "Tank", 1f);
banner.Points = 4f;
Expect(banner.Sample(1.08f, out float bannerAlpha, out float bannerSlide), true, "Tactical banner animates in");
Near(bannerAlpha, 0.5f, "Tactical banner fades in");
Near(bannerSlide, 6f, "Tactical banner slides in");
banner.Replace("Objective complete", "Hold the airfield", 2f);
Expect(banner.Title == "Objective complete" && banner.Detail == "Hold the airfield" && !banner.Points.HasValue, true,
    "Tactical banner replaces a rapid event and drops its points");
Expect(banner.Sample(4.36f, out bannerAlpha, out _), true, "Tactical replacement starts its own lifetime");
Near(bannerAlpha, 0.5f, "Tactical banner fades out");
Expect(banner.Sample(4.5f, out _, out _), false, "Tactical banner expires after 2.5 seconds");
banner.Clear();
Expect(banner.Sample(2f, out _, out _), false, "Tactical banner clears with the HUD");

var pulse = new TacticalPulse();
pulse.Observe(2f, 0f);
Near(pulse.Strength(0f), 0f, "Tactical first reading does not pulse");
pulse.Observe(1f, 1f);
Near(pulse.Strength(1.15f), 0.5f, "Tactical change pulse decays");
pulse.Observe(1f, 1.4f);
Near(pulse.Strength(1.4f), 0f, "Tactical unchanged readings never restart a pulse");

foreach (var sample in new[] { (0f, 0), (360f, 0), (-1f, 359), (359.8f, 0), (721f, 1), (-721f, 359), (90f, 90) })
    Near(TacticalLayout.Heading(sample.Item1), sample.Item2, "Tactical heading wraps at north");

void Fail(string description)
{
    failures++;
    Console.Error.WriteLine($"FAIL: {description}");
}

void Expect(bool actual, bool expected, string description)
{
    checks++;
    if (actual != expected)
        Fail(description + $": expected {expected}, got {actual}");
}

void Near(float actual, float expected, string description)
{
    checks++;
    if (!(Math.Abs(actual - expected) <= 0.00001f))
        Fail(description + $": expected {expected}, got {actual}");
}

foreach (HudStyle style in System.Enum.GetValues<HudStyle>())
foreach (HudCameraView view in System.Enum.GetValues<HudCameraView>())
foreach (NativeCockpitHud preference in System.Enum.GetValues<NativeCockpitHud>())
for (int flags = 0; flags < 16; flags++)
{
    var desired = HudViewPolicy.DesiredMode(style, view, (flags & 1) != 0, (flags & 2) != 0,
        (flags & 4) != 0, (flags & 8) != 0, preference);
    NativeCockpitHud? expected = style != HudStyle.Native
        ? view == HudCameraView.Cockpit && (flags & 4) == 0 ? preference : NativeCockpitHud.Flat : view switch
    {
        HudCameraView.Chase when (flags & 1) != 0 => NativeCockpitHud.Flat,
        HudCameraView.Orbit when (flags & 2) != 0 => NativeCockpitHud.Flat,
        HudCameraView.Cockpit when (flags & 4) != 0 => preference,
        HudCameraView.HudView when (flags & 8) != 0 => NativeCockpitHud.Flat,
        _ => null
    };
    Expect(desired == expected, true, $"Mode {style} {view} {flags} {preference}");
}

foreach (int setting in new[] { 0, 1, 2 })
{
    Expect(HudViewPolicy.FlatWeapons(setting, nativeFlat: false) == setting, true, $"Weapons {setting} unchanged outside Native flat");
    Expect(HudViewPolicy.FlatWeapons(setting, nativeFlat: true) == (setting == 0 ? 1 : setting), true, $"Weapons {setting} in Native flat");
}

HudCameraView noseView = HudViewPolicy.Resolve(HudCameraView.Other, hudViewShowing: true);
Expect(HudViewPolicy.HasRwrMapLayout(true, true, false, 300f, 300f), true,
    "RWR keeps using the laid-out 300 px map bounds during a renderer-only map disable");
Expect(HudViewPolicy.HasRwrMapLayout(true, true, false, 300f, 300f) &&
    !HudViewPolicy.HasRwrMapLayout(false, true, false, 300f, 300f) &&
    !HudViewPolicy.HasRwrMapLayout(true, false, false, 300f, 300f) &&
    !HudViewPolicy.HasRwrMapLayout(true, true, true, 300f, 300f) &&
    !HudViewPolicy.HasRwrMapLayout(true, true, false, 0f, 300f) &&
    !HudViewPolicy.HasRwrMapLayout(true, true, false, 300f, 10f), true,
    "RWR map placement requires an enabled HUD anchor, minimised map and usable dimensions");
foreach (bool active in new[] { false, true })
    foreach (bool custom in new[] { false, true })
        foreach (bool shown in new[] { false, true })
            foreach (bool maximized in new[] { false, true })
                foreach (bool hidden in new[] { false, true })
                    Expect(HudViewPolicy.HoldsCustomLayout(active, custom, shown, maximized, hidden),
                        active && custom && shown && !maximized && !hidden,
                        $"Custom layout render guard active={active}, custom={custom}, view={shown}, map={maximized}, hidden={hidden}");
Expect(HudViewPolicy.HideLegacyCanvases(true, false, false, true), true, "The HUD toggle hides owned legacy canvases");
Expect(HudViewPolicy.HideLegacyCanvases(true, true, false, true), false, "The HUD toggle respects the stock HUD view");
Expect(HudViewPolicy.HideLegacyCanvases(false, true, true, true), true, "HIDE UI hides owned legacy canvases even in the stock HUD view");
Expect(HudViewPolicy.HideLegacyCanvases(false, false, true, false), false, "HIDE UI leaves unowned canvases to the game");
Expect(HudViewPolicy.HideLegacyCanvases(false, false, false, true), false, "Showing both UI and HUD restores the owned canvases");
void Speaker(string line, string speaker, string body)
{
    UIPlus.Helpers.MissionSpeaker.TrySplit(line, out string s, out string b);
    Expect(s == speaker && b == body, true, $"mission speaker: '{line}' -> '{s}' / '{b}'");
}
Speaker("[Overlord] Bandits inbound", "Overlord", "Bandits inbound");
Speaker("Overlord: Bandits inbound", "Overlord", "Bandits inbound");
Speaker("Overlord : Bandits inbound", "Overlord", "Bandits inbound");
Speaker("Sky Eye 2: Cleared hot", "Sky Eye 2", "Cleared hot");
Speaker("Mission starts at 12:30", "", "Mission starts at 12:30");
Speaker("See https://example.org now", "", "See https://example.org now");
Speaker("Well. That went badly: retreat", "", "Well. That went badly: retreat");
Speaker("This is a very long sentence before a colon: text", "", "This is a very long sentence before a colon: text");
Speaker("Overlord:", "", "Overlord:");
Speaker("[] nothing", "", "[] nothing");
Speaker("Plain line", "", "Plain line");
Speaker("<link=\"faction:BDF\">Overlord</link>: Bandits inbound", "<link=\"faction:BDF\">Overlord</link>", "Bandits inbound");
Speaker("[<link=\"enemy\"><color=red>Overlord</color></link>] Attack", "<link=\"enemy\"><color=red>Overlord</color></link>", "Attack");
Speaker("<color=#123456><link=\"friendly\">[HQ]</link></color> Hold", "<color=#123456><link=\"friendly\">HQ</link></color>", "Hold");
Speaker("HQ: Read <link=\"enemy\">this</link>", "HQ", "Read <link=\"enemy\">this</link>");
Speaker("<color=red>HQ</color>: <color=blue>Hold</color>", "<color=red>HQ</color>", "<color=blue>Hold</color>");
Speaker("<link=\"faction:Unknown\">HQ</link>: Hold", "<link=\"faction:Unknown\">HQ</link>", "Hold");
Speaker("<link=\"faction:Boscali\">Sky Eye 2</link>: Hold", "<link=\"faction:Boscali\">Sky Eye 2</link>", "Hold");
Speaker("No speaker <link=\"enemy\">here</link>", "", "No speaker <link=\"enemy\">here</link>");
MissionSpeaker.Relation? TestFaction(string name) => name.Equals("BDF", StringComparison.OrdinalIgnoreCase)
    || name.Equals("Boscali", StringComparison.OrdinalIgnoreCase) ? MissionSpeaker.Relation.Friendly : null;
foreach (string id in new[] { "friendly", "FRIENDLY", "faction: bDf ", "Faction:Boscali" })
    Expect(MissionSpeaker.TaggedRelation(id, TestFaction) == MissionSpeaker.Relation.Friendly, true, "friendly affiliation " + id);
Expect(MissionSpeaker.TaggedRelation("enemy", TestFaction) == MissionSpeaker.Relation.Enemy, true, "enemy affiliation");
Expect(MissionSpeaker.TaggedRelation("neutral", TestFaction) == MissionSpeaker.Relation.Neutral, true, "neutral affiliation");
Expect(MissionSpeaker.TaggedRelation("faction:Unknown", TestFaction) == null, true, "unknown faction permits fallback");
Expect(MissionSpeaker.TaggedRelation("player:123", TestFaction) == null, true, "unrelated link permits fallback");
string nestedSpeaker = "<color=red><link=\"faction:BDF\"><b>HQ</b></link></color>";
Expect(MissionSpeaker.Affiliation(nestedSpeaker) == "faction:BDF", true, "nested colour and link affiliation");
Expect(MissionSpeaker.HasColour(nestedSpeaker), true, "nested author colour recognised");
Expect(MissionSpeaker.DisplayName(nestedSpeaker, true) == "<b>HQ</b>", true, "affiliation overrides author colour and strips links");
Expect(MissionSpeaker.DisplayName(nestedSpeaker, false) == "<color=red><b>HQ</b></color>", true, "fallback retains author colour");
Expect(MissionSpeaker.PlainName(nestedSpeaker) == "HQ", true, "automatic lookup uses plain speaker");
Expect(MissionSpeaker.Affiliation("HQ") == "", true, "body-only link cannot supply speaker affiliation");
Expect(MissionSpeaker.Affiliation("<link=enemy>Sky</link> Eye") == "", true, "partial speaker link supplies no affiliation");

Expect(HudViewPolicy.Shows(noseView, chase: false, orbit: false, cockpit: false, hudView: true), true,
    "ArcadeCam HUD view shows the HUD independently of the chase setting");
Expect(HudViewPolicy.AttachesToCamera(noseView, chase: false, hudView: true), true,
    "ArcadeCam HUD view uses camera attachment");
Expect(HudViewPolicy.Shows(noseView, chase: true, orbit: true, cockpit: true, hudView: false), false,
    "Turning HUD view off suppresses UI Plus even if the other views are enabled");
Expect(HudViewPolicy.AttachesToCamera(noseView, chase: true, hudView: false), false,
    "Turning HUD view off returns camera-attached widgets");
HudCameraView legacyChase = HudViewPolicy.Resolve(HudCameraView.Chase, hudViewShowing: false);
Expect(HudViewPolicy.AttachesToCamera(legacyChase, chase: true, hudView: false), true,
    "With no bridge flag, stock chase still attaches");
Expect(HudViewPolicy.Shows(legacyChase, chase: false, orbit: true, cockpit: true, hudView: true), false,
    "With no bridge flag, the HUD-view switch does not turn on disabled chase");
HudCameraView legacyOther = HudViewPolicy.Resolve(HudCameraView.Other, hudViewShowing: false);
Expect(HudViewPolicy.Shows(legacyOther, chase: true, orbit: true, cockpit: true, hudView: true), false,
    "An unknown camera does not get a HUD with older or absent ArcadeCam");
Expect(HudViewPolicy.Resolve(HudCameraView.Cockpit, hudViewShowing: true) == HudCameraView.HudView, true,
    "The ArcadeCam flag wins even if the nose camera shares a stock camera state");

Near(CapacitorReadout.WholeKj(0f), 0f, "An empty capacitor reads zero kJ");
Near(CapacitorReadout.WholeKj(411.49f), 411f, "Stored energy rounds down below half a kJ");
Near(CapacitorReadout.WholeKj(411.5f), 412f, "Stored energy rounds half a kJ up like the native readout");
Near(CapacitorReadout.WholeKj(900.51f), 901f, "Capacity also uses whole kJ");
float chargeRate = CapacitorReadout.SmoothRate(0f, 6f, 0.5f);
Near(chargeRate, 12f * (1f - MathF.Exp(-1f)), "The capacitor rate smooths over a half-second time constant");
float firstQuarter = CapacitorReadout.SmoothRate(0f, 3f, 0.25f);
Near(CapacitorReadout.SmoothRate(firstQuarter, 3f, 0.25f), chargeRate, "Smoothing is independent of the sample interval");
Near(CapacitorReadout.SmoothRate(chargeRate, 0f, 0f), chargeRate, "A paused physics clock keeps the last valid rate");
Near(CapacitorReadout.Direction(chargeRate), 1f, "Charging points up");
Near(CapacitorReadout.Direction(CapacitorReadout.SmoothRate(chargeRate, -15f, 0.5f)), -1f, "Draining points down");
Near(CapacitorReadout.Direction(CapacitorReadout.SmoothRate(chargeRate, 0f, 2f)), 0f, "The indicator fades out once the capacitor stops changing");
Near(CapacitorReadout.Direction(-0.99f), 0f, "Small negative rates are hidden too");

Rect nozzleRect = new(-50f, -50f, 100f, 100f);
// Reference-pixel bounds from the stock Vortex and FastBomber1 HUD extras at their rest angles.
Rect nozzleRest = HudTrayLayout.Union(nozzleRect, new Rect(-50.7f, -49.7f, 100f, 100f));
nozzleRest = HudTrayLayout.Union(nozzleRest, new Rect(-45.2f, 55.8f, 87.025f, 15f));
Rect wingRest = HudTrayLayout.Union(new Rect(-45.0f, -87.4f, 46.338718f, 185.34793f),
    new Rect(-135.67834f, -92.11656f, 135.94834f, 103.97656f));
foreach (var (style, strip, thunder, nozzleWidth, wingWidth, height) in new[]
{
    ("Arcade", false, false, 125.04f, 108.13f, 150f),
    ("Wingman", false, false, 125.04f, 108.13f, 150f),
    ("Plus", false, false, 125.04f, 108.13f, 150f),
    ("Thunder", false, true, 108.37f, 93.72f, 130f),
    ("Dashboard", true, false, 83.36f, 72.09f, 100f),
    ("Analog", true, false, 83.36f, 72.09f, 100f),
})
{
    float slot = HudTrayLayout.Slot(strip, thunder, stacked: false);
    var (nozzleFootprint, _) = HudTrayLayout.Fit(nozzleRest, slot);
    var (wingFootprint, _) = HudTrayLayout.Fit(wingRest, slot);
    Near(MathF.Round(nozzleFootprint.width, 2), nozzleWidth, $"{style} restores the Vortex's fitted nozzle width");
    Near(nozzleFootprint.height, height, $"{style} fits the entire nozzle and label within the slot");
    Near(MathF.Round(wingFootprint.width, 2), wingWidth, $"{style} restores the FastBomber1's fitted wing gauge width");
    Near(wingFootprint.height, height, $"{style} fits the wing gauge's rest pose within the slot");
}
Near(HudTrayLayout.Slot(false, false, stacked: true), 67.5f, "Plus keeps its smaller stacked gear and autopilot slots");
Near(nozzleRest.center.y, 10.4f, "The label above the nozzle moves the centre of its fixed footprint");
Expect(HudTrayLayout.SameRect(nozzleRect, new Rect(-50f, -50f, 100.0001f, 100f)), true,
    "Subpixel differences from reparenting do not invalidate a tray measurement");
Expect(HudTrayLayout.SameRect(nozzleRect, new Rect(-60f, -50f, 120f, 100f)), false,
    "A real authored resize invalidates the tray measurement");
var (offsetFootprint, _) = HudTrayLayout.Fit(HudTrayLayout.AuthoredFallback(new Rect(0f, -20f, 200f, 80f)), 150f);
Near(offsetFootprint.center.x, 75f, "The tray accounts for a gauge whose authored pivot is at an edge");
Near(offsetFootprint.height, 60f, "The tray preserves the aspect ratio of a non-square gauge");
Near(HudTrayLayout.AuthoredFallback(new Rect(0f, 0f, 0f, 0f)).width, 100f,
    "A transform-only gauge gets a predictable footprint");

Expect(KillFeedFilter.Shows(KillFeedMode.All, KillFeedEvent.Kill, false, false, false), true,
    "The extra switches do not suppress ordinary kills");
Expect(KillFeedFilter.Shows(KillFeedMode.Mine, KillFeedEvent.Kill, false, true, true), false,
    "Mine hides unrelated kills");
Expect(KillFeedFilter.Shows(KillFeedMode.All, KillFeedEvent.Intercept, false, true, false), true,
    "All includes unrelated intercepts when enabled");
Expect(KillFeedFilter.Shows(KillFeedMode.Mine, KillFeedEvent.Intercept, false, true, true), false,
    "Mine hides unrelated intercepts");
Expect(KillFeedFilter.Shows(KillFeedMode.Mine, KillFeedEvent.Intercept, true, true, false), true,
    "Mine includes local intercepts");
Expect(KillFeedFilter.Shows(KillFeedMode.Mine, KillFeedEvent.Intercept, true, false, true), false,
    "The intercept switch hides even local intercepts");
Expect(KillFeedFilter.Shows(KillFeedMode.All, KillFeedEvent.Player, false, false, true), true,
    "All shows player notices independently of intercepts");
Expect(KillFeedFilter.Shows(KillFeedMode.Mine, KillFeedEvent.Player, false, false, true), true,
    "Mine still shows other players' join and leave notices");
Expect(KillFeedFilter.Shows(KillFeedMode.All, KillFeedEvent.Player, false, true, false), false,
    "The player switch hides join and leave notices");
foreach (KillFeedEvent kind in Enum.GetValues<KillFeedEvent>())
    Expect(KillFeedFilter.Shows(KillFeedMode.Off, kind, true, true, true), false, $"Off hides {kind} events");

Near(PusherThrottle.Signed(-0.2f), -1f, "Reverse clamps below the input range");
Near(PusherThrottle.Signed(0f), -1f, "Zero raw input is full reverse");
Near(PusherThrottle.Signed(0.235f), -0.5f, "Reverse uses its own half of the axis");
Near(PusherThrottle.Signed(0.47f), 0f, "The reverse dead-band edge is neutral");
Near(PusherThrottle.Signed(0.5f), 0f, "The native idle band stays neutral");
Near(PusherThrottle.Signed(0.53f), 0f, "The forward dead-band edge is neutral");
Near(PusherThrottle.Signed(0.765f), 0.5f, "Forward uses its own half of the axis");
Near(PusherThrottle.Signed(1f), 1f, "One raw input is full forward");
Near(PusherThrottle.Signed(1.2f), 1f, "Forward clamps above the input range");
Near(PusherThrottle.Signed(0.15f, 0.3f, 0.6f), -0.5f, "Other pusher aircraft can use their own reverse band");
Near(PusherThrottle.Signed(0.8f, 0.3f, 0.6f), 0.5f, "Other pusher aircraft can use their own forward band");
foreach (var (width, pivot, map) in new[] { (1218f, 321f / 1218f, 322f), (1410f, 513f / 1410f, 322f), (1218f, 0.5f, 0f) })
{
    float pivotAt = HudLayoutMath.CentredPivot(width, pivot, map);
    float pairLeft = pivotAt - pivot * width - map, pairRight = pivotAt + (1f - pivot) * width;
    Expect(Math.Abs(pairLeft + pairRight) < 0.01f, true, $"A {width} wide panel with a {map} wide map is centred as a pair");
}
foreach (var (command, full, compact) in new[] { (0f, "0%", "0%"), (0.6f, "FWD 60%", "60%"), (-0.4f, "REV 40%", "R40"),
    (1f, "FWD 100%", "100%"), (-1f, "REV 100%", "R100"), (-0.004f, "0%", "0%"), (0.004f, "0%", "0%") })
{
    Expect(PusherThrottle.Reading(command) == full, true, $"Pusher command {command} reads {full}");
    Expect(PusherThrottle.Reading(command, compact: true) == compact, true, $"Pusher command {command} reads {compact} where space is tight");
    Expect(PusherThrottle.Reversing(command), full.StartsWith("REV"), $"Pusher command {command} is coloured as reverse only when it reads so");
}
Expect(PusherThrottle.Source(PusherThrottle.Gauge(true, true, 0.5f), false) == PusherSource.Gauge, true,
    "A two-sided gauge with an interior neutral point detects a pusher even without a known engine");
Expect(PusherThrottle.Source(PusherThrottle.Gauge(true, false, 0.5f), true) == PusherSource.None, true,
    "An explicitly single-sided gauge takes precedence over the engine fallback");
Expect(PusherThrottle.Source(PusherThrottle.Gauge(true, true, 0f), false) == PusherSource.None, true,
    "The UFO anti-gravity gauge uses an endpoint split even with two image references");
Expect(PusherThrottle.Source(PusherThrottle.Gauge(true, true, 0.25f, 0.25f), false) == PusherSource.None, true,
    "A split with no usable reverse span is not a reversible gauge");
Expect(PusherThrottle.Source(PusherThrottle.Gauge(false, false, null), true) == PusherSource.Engine, true,
    "A known engine can detect a pusher where there is no custom-axis gauge");
Expect(PusherThrottle.Source(PusherThrottle.Gauge(true, true, null), false) == PusherSource.Gauge, true,
    "Two bars can detect a pusher if the band's fields are unavailable");
Expect(PusherThrottle.ShouldRefreshGauge(false, PusherGauge.Missing, false, true), false,
    "A missing gauge waits for the next poll");
Expect(PusherThrottle.ShouldRefreshGauge(false, PusherGauge.Missing, true, true), true,
    "A missing gauge is rechecked during the spawn window");
Expect(PusherThrottle.ShouldRefreshGauge(false, PusherGauge.SingleSided, true, true), true,
    "A single-sided gauge does not prevent discovery of a late reversible gauge");
Expect(PusherThrottle.ShouldRefreshGauge(false, PusherGauge.Missing, true, false), false,
    "Periodic discovery stops after the spawn window");
Expect(PusherThrottle.ShouldRefreshGauge(false, PusherGauge.Reversible, true, true), false,
    "A reversible gauge stays cached on the same HUD");
Expect(PusherThrottle.ShouldRefreshGauge(true, PusherGauge.Missing, false, false), true,
    "A HUD rebuild retries a negative result even after the spawn window");
Expect(PusherThrottle.ShouldRefreshGauge(true, PusherGauge.Reversible, false, false), true,
    "A HUD rebuild validates a previously detected gauge");

int[] petals = new int[WeaponStarLayout.Petals];
const int EmptyPetal = WeaponStarLayout.Empty, LinkPetal = WeaponStarLayout.Link, AutoPetal = WeaponStarLayout.Auto;
WeaponStarLayout.Assign(new[] { 10, 20, 30 }, 20, false, false, petals);
Expect(petals.SequenceEqual(new[] { 10, 20, 30, EmptyPetal, EmptyPetal, EmptyPetal, EmptyPetal, EmptyPetal }), true,
    "Weapons fill the petals clockwise from the top when neither toggle is eligible");
WeaponStarLayout.Assign(new[] { 0, 1, 2, 3, 4, 5 }, 3, true, true, petals);
Expect(petals.SequenceEqual(new[] { LinkPetal, 0, 1, 2, AutoPetal, 3, 4, 5 }), true,
    "LINK is top and AUTO bottom without changing weapon order");
WeaponStarLayout.Assign(new[] { 0, 1, 2, 3, 4, 5, 6 }, 3, false, true, petals);
Expect(petals.SequenceEqual(new[] { 0, 1, 2, 3, AutoPetal, 4, 5, 6 }), true,
    "When only AUTO is eligible the top petal is available to weapons");
WeaponStarLayout.Assign(new[] { 0, 1, 2, 3, 4 }, 3, true, false, petals);
Expect(petals.SequenceEqual(new[] { LinkPetal, 0, 1, 2, 3, 4, EmptyPetal, EmptyPetal }), true,
    "When only LINK is eligible the bottom petal is available to weapons");
WeaponStarLayout.Assign(Array.Empty<int>(), -1, true, false, petals);
Expect(petals[0] == LinkPetal && petals.Skip(1).All(p => p == EmptyPetal), true,
    "A plane with fixed guns and no weapon petals can still link guns");
WeaponStarLayout.Assign(Enumerable.Range(0, 7).ToArray(), 3, true, true, petals);
Expect(petals.SequenceEqual(new[] { 0, 1, 2, 3, 4, 5, 6, EmptyPetal }), true,
    "Overflow drops the toggles and preserves the complete weapon order");
WeaponStarLayout.Assign(Enumerable.Range(0, 8).ToArray(), 3, true, false, petals);
Expect(petals.SequenceEqual(Enumerable.Range(0, 8)), true, "A full star gives every petal to a weapon");
WeaponStarLayout.Assign(Enumerable.Range(0, 10).ToArray(), 1, true, true, petals);
Expect(petals.SequenceEqual(new[] { 8, 9, 0, 1, 2, 3, 4, 5 }), true,
    "Large loadouts retain the same selected-centred weapon window");

Expect(HangarListOptions.SearchKey(" MiG–21 k ") == "MIG21K", true, "Hangar search ignores case, dashes and spaces");
string query = HangarListOptions.SearchKey("mig21");
Expect(HangarListOptions.Matches("MIG21K", "FISHBED", query), true, "Hangar search matches partial codes");
Expect(HangarListOptions.Matches("FS12", "REVOKER", "VOKE"), true, "Hangar search matches full names");
Expect(HangarListOptions.Matches("FS12", "REVOKER", ""), true, "Empty hangar search matches every tile");
string[] filtered = new[] { "Mig-21K", "FS-12", "MiG-21B" }.Where(code =>
    HangarListOptions.Matches(HangarListOptions.SearchKey(code), "", query)).ToArray();
Expect(filtered.SequenceEqual(new[] { "Mig-21K", "MiG-21B" }), true, "Filtering preserves vanilla ordering");
Expect(HangarListOptions.SearchAction(false, true, true, 3) == HangarSearchAction.None, true, "Unfocused search ignores keys");
Expect(HangarListOptions.SearchAction(true, true, true, 3) == HangarSearchAction.Clear, true, "Focused Esc clears search before Enter");
Expect(HangarListOptions.SearchAction(true, false, true, 3) == HangarSearchAction.SelectFirst, true, "Enter selects first visible match");
Expect(HangarListOptions.SearchAction(true, false, true, 0) == HangarSearchAction.None, true, "Enter with no matches selects nothing");
Expect(HangarListOptions.EffectiveStyle(HangarListStyle.CompactGrid, false, true) == HangarListStyle.CompactGrid, true, "Compact grid requires the stock inventory");
Expect(HangarListOptions.EffectiveStyle(HangarListStyle.CompactGrid, true, true) == HangarListStyle.Vanilla, true, "New Loadouts takes priority over Compact grid");
Expect(HangarListOptions.EffectiveStyle(HangarListStyle.CompactGrid, false, false) == HangarListStyle.Vanilla, true, "Replacement grids stay vanilla");
Expect(HangarListOptions.EffectiveStyle(HangarListStyle.Vanilla, false, true) == HangarListStyle.Vanilla, true, "Vanilla does not build a custom grid");
Expect(HangarListOptions.Listed(UnavailableAircraft.Fade, false, true), true, "Fade keeps aircraft this airbase cannot launch in the list");
Expect(HangarListOptions.Listed(UnavailableAircraft.Hide, false, true), false, "Hide removes aircraft this airbase cannot launch");
Expect(HangarListOptions.Listed(UnavailableAircraft.Hide, true, true), true, "Hide keeps the aircraft this airbase can launch");
Expect(HangarListOptions.Listed(UnavailableAircraft.Hide, false, false), true, "Hide never empties the list");
Expect(HangarListOptions.AvailableCount(8, 23) == "8 OF 23 AVAILABLE", true, "The list header counts what this airbase can launch");
Expect(HangarListOptions.AvailableCount(23, 23) == "23 AVAILABLE", true, "The list header stays short when everything can launch");
Expect(HangarListOptions.DefaultStyle == HangarListStyle.SideListRank, true, "New installs default to Side list by rank");
Expect(HangarListOptions.EffectiveStyle((HangarListStyle)4, false, true) == HangarListStyle.Vanilla, true, "Unimplemented styles fall back to Vanilla");
Expect(HangarListOptions.EffectiveStyle(HangarListStyle.SideListRole, false, true) == HangarListStyle.SideListRank,
    true, "A saved role list loads as Side list by rank");
Expect(HangarListOptions.ReleasedStyles.SequenceEqual(new[] { HangarListStyle.Vanilla, HangarListStyle.CompactGrid, HangarListStyle.SideListRank }) &&
    HangarListOptions.ReleasedStyles.All(style => HangarListOptions.ReleasedStyle(style) == style),
    true, "Only the three released hangar styles are offered and retained");
Expect(HangarListOptions.EffectiveStyle(HangarListStyle.SideListRole, true, true) == HangarListStyle.Vanilla,
    true, "Migrated role-list selections still respect compatibility fallback");
Expect(HangarListOptions.RoleOf(HangarUnitKind.Aircraft, 0.8f, 0.3f, 0f) == HangarRole.Fighter, true, "Mostly anti-air aircraft are fighters");
Expect(HangarListOptions.RoleOf(HangarUnitKind.Aircraft, 0.2f, 0.9f, 0f) == HangarRole.Attack, true, "Mostly anti-surface aircraft are strike and attack");
Expect(HangarListOptions.RoleOf(HangarUnitKind.Aircraft, 0f, 0.9f, 1f) == HangarRole.Bomber, true, "Strategic anti-surface aircraft are bombers");
Expect(HangarListOptions.RoleOf(HangarUnitKind.Aircraft, 0f, 0f, 0f) == HangarRole.Support, true, "Aircraft without role weights are support and transport");
Expect(HangarListOptions.RoleOf(HangarUnitKind.Helicopter, 0.9f, 0f, 0f) == HangarRole.Helicopter, true, "Helicopters group together whatever their weapons");
Expect(HangarListOptions.RoleOf(HangarUnitKind.Sea, 0f, 1f, 0f) == HangarRole.Sea, true, "Ships group together");
foreach (var stockRole in new (string Name, float Air, float Ground, float Radar, HangarRole Expected)[]
{
    ("Vortex", 1f, 0.456f, 0.328f, HangarRole.Fighter),
    ("Revoker", 1f, 0.456f, 0.328f, HangarRole.Fighter),
    ("Ifrit", 1f, 0.456f, 0.328f, HangarRole.Fighter),
    ("Medusa", 0.36f, 0.312f, 1f, HangarRole.ElectronicWarfare),
    ("Cricket", 0.44f, 0.56f, 0f, HangarRole.Multirole),
    ("Compass", 0.624f, 0.64f, 0f, HangarRole.Multirole),
    ("Vagrant", 0.624f, 0.64f, 0f, HangarRole.Multirole),
    ("Brawler", 0.3f, 0.8f, 0f, HangarRole.Attack),
    ("Tarantula (fixed-wing kind)", 0.272f, 0.896f, 0f, HangarRole.Attack),
    ("Darkreach", 0f, 1f, 0f, HangarRole.Bomber),
    ("Alkyon AB-4", 0.7f, 1f, 0f, HangarRole.Bomber),
})
    Expect(HangarListOptions.RoleOf(HangarUnitKind.Aircraft, stockRole.Air, stockRole.Ground, 0f, stockRole.Radar) ==
        stockRole.Expected, true, stockRole.Name + " groups by its stock role weights");
Expect(HangarListOptions.RoleOf(HangarUnitKind.Helicopter, 0.272f, 0.896f, 0f) == HangarRole.Helicopter &&
    HangarListOptions.RoleOf(HangarUnitKind.Ground, 0f, 1f, 1f, 1f) == HangarRole.Ground, true,
    "Helicopters and ground vehicles keep their kind before role weights are considered");
Expect(HangarListOptions.RoleOf(HangarUnitKind.Aircraft, 0.01f, 0.01f, 1f, 1f) == HangarRole.Support &&
    HangarListOptions.RoleOf(HangarUnitKind.Aircraft, 1f, 1f, 1f, 0.9f) == HangarRole.ElectronicWarfare &&
    HangarListOptions.RoleOf(HangarUnitKind.Aircraft, 0.5f, 0.95f, 0f) == HangarRole.Bomber &&
    HangarListOptions.RoleOf(HangarUnitKind.Aircraft, 0.49f, 0.7f, 0f) == HangarRole.Attack &&
    HangarListOptions.RoleOf(HangarUnitKind.Aircraft, 0.5f, 0.7f, 0f) == HangarRole.Multirole, true,
    "Role thresholds and precedence match support, EW, bomber, attack and multirole rules");
var roleOverrides = HangarListOptions.ParseRoleOverrides(" ab-4 = Support; FS-12=Attack; bad; =Bomber; X=99; Y=wat; Z=Fighter,Attack; fs-12=Multirole; Fancy Jet=ElectronicWarfare");
Expect(roleOverrides.Count == 3 &&
    HangarListOptions.OverrideRole(roleOverrides, "AB-4", "Alkyon AB-4", HangarRole.Bomber) == HangarRole.Support &&
    HangarListOptions.OverrideRole(roleOverrides, "fs-12", "Revoker", HangarRole.Fighter) == HangarRole.Multirole &&
    HangarListOptions.OverrideRole(roleOverrides, "MOD", "fancy jet", HangarRole.Support) == HangarRole.ElectronicWarfare &&
    HangarListOptions.OverrideRole(roleOverrides, "OTHER", "Other", HangarRole.Attack) == HangarRole.Attack,
    true, "Role overrides ignore malformed entries and use case-insensitive code or name matches");
Expect(HangarListOptions.ParseRoleOverrides(null!).Count == 0, true, "Missing role overrides use automatic classification");
var rankFolds = HangarListOptions.ParseFolded(" 3,0,3,bad,-1,2.5", false);
Expect(rankFolds.SetEquals(new[] { 0, 3 }) && HangarListOptions.SerializeFolded(rankFolds, false) == "0,3",
    true, "Folded ranks parse tolerantly, deduplicate and serialize in rank order");
var roleFolds = HangarListOptions.ParseFolded("bomBer,ElectronicWarfare,Bomber,0,nope", true);
string roleFoldText = HangarListOptions.SerializeFolded(roleFolds, true);
Expect(roleFoldText == "Bomber,ElectronicWarfare" &&
    HangarListOptions.ParseFolded(roleFoldText, true).SetEquals(roleFolds), true,
    "Role folds persist by enum name and survive a round trip");
Expect(HangarListOptions.ParseFolded(null!, false).Count == 0 &&
    HangarListOptions.SerializeFolded(Array.Empty<int>(), true) == "", true, "Empty fold sets leave all groups open");
int[] foldGroups = { 0, 0, 1, 3, 3, 4 };
Expect(HangarListOptions.VisibleRows(foldGroups, rankFolds, false).SequenceEqual(new[] { false, false, true, false, false, true }),
    true, "Folding hides every row in its group while retaining rows in other groups");
Expect(HangarListOptions.VisibleRows(foldGroups, rankFolds, true).All(v => v) &&
    rankFolds.SetEquals(new[] { 0, 3 }) &&
    HangarListOptions.VisibleRows(foldGroups, rankFolds, false).Count(v => v) == 2, true,
    "Search temporarily ignores folds and clearing search restores them");
var foldedLayout = HangarListOptions.FoldLayout(foldGroups, rankFolds, false, 36f, 30f, out float foldedHeight);
Expect(foldedLayout.Length == 6 && foldedLayout[2].HeaderTop == 30f && foldedLayout[2].RowTop == 60f &&
    foldedLayout[3].HeaderTop == 96f && foldedLayout[5].HeaderTop == 126f && foldedHeight == 192f,
    true, "Folded groups retain headers and consume no hidden-row spacing");
var searchLayout = HangarListOptions.FoldLayout(foldGroups, rankFolds, true, 36f, 30f, out float searchHeight);
Expect(searchLayout.All(row => row.Visible) && searchHeight == 336f, true,
    "Search layout includes the full matching roster and all group headers");
var emptyFoldLayout = HangarListOptions.FoldLayout(Array.Empty<int>(), rankFolds, false, 36f, 30f, out float emptyHeight);
Expect(emptyFoldLayout.Length == 0 && emptyHeight == 0f, true, "Empty search results have zero content height");
var byRole = HangarListOptions.ByKey(new[] { ("UH-90", 3 * 1000 + 1), ("F-99", 0 * 1000 + 2), ("A-19", 1 * 1000 + 2), ("CI-22", 0 * 1000 + 0) }, r => r.Item2);
Expect(string.Join(",", byRole.Select(r => r.Item1)) == "CI-22,F-99,A-19,UH-90", true, "Side list by role orders groups, then rank within a group");
Expect(WeaponPickerOptions.Category(true, true, false, false, false, false, false, 0.9f, 0.1f) == WeaponCategory.AirToAir, true, "Anti-air missiles are air-to-air");
Expect(WeaponPickerOptions.Category(true, true, false, false, false, false, false, 0.1f, 0.9f) == WeaponCategory.AirToGround, true, "Anti-surface missiles are air-to-ground");
Expect(WeaponPickerOptions.Category(true, false, false, true, false, false, false, 0f, 1f) == WeaponCategory.Bombs, true, "Glide bombs are bombs");
Expect(WeaponPickerOptions.Category(true, false, false, false, false, true, false, 1f, 1f) == WeaponCategory.Guns, true, "Lasers sit with the guns");
Expect(WeaponPickerOptions.Category(false, false, false, false, false, false, false, 0f, 0f) == WeaponCategory.Other, true, "Mounts without weapon info (tanks, pods) are Other");
var weaponKeys = new List<(string, WeaponCategory?)> { ("EMPTY", null), ("AAM29SCYTHE", WeaponCategory.AirToAir), ("AGM48X2", WeaponCategory.AirToGround), ("AAM36SCIMITAR", WeaponCategory.AirToAir) };
Expect(string.Join(",", WeaponPickerOptions.Visible(weaponKeys, -1, "")) == "0,1,2,3", true, "All tab shows every option in the stock order");
Expect(string.Join(",", WeaponPickerOptions.Visible(weaponKeys, (int)WeaponCategory.AirToAir, "")) == "0,1,3", true, "A tab filters by category and keeps Empty");
Expect(string.Join(",", WeaponPickerOptions.Visible(weaponKeys, -1, HangarListOptions.SearchKey("scim"))) == "0,3", true, "Search filters by name and keeps Empty");
Expect(WeaponPickerOptions.Step(-1, 1, 5) == 0 && WeaponPickerOptions.Step(4, 1, 5) == 4 && WeaponPickerOptions.Step(0, -8, 5) == 0, true, "Weapon picker arrows clamp at the ends");
Expect(WeaponPickerOptions.DefaultStyle == WeaponPickerStyle.Popup, true, "Weapon picker defaults to Popup");
var stockColumn = new HangarBottomOptions.Span(0f, 283f);
var wideColumn = HangarBottomOptions.LeftColumn(0f, 380f);
Expect(wideColumn.Left == 0f && wideColumn.Width == 380f, true, "The bottom column matches the side list width");
var middle = HangarBottomOptions.Middle(new HangarBottomOptions.Span(286f, 1641f), stockColumn, wideColumn, 1637f);
Expect(middle.Left == 383f && middle.Right == 1637f, true, "The middle keeps its stock gutter and stops at the stats");
var bottomInset = HangarBottomOptions.KeepInsets(new HangarBottomOptions.Span(6f, 278f), stockColumn, wideColumn);
Expect(bottomInset.Left == 6f && bottomInset.Right == 375f, true, "Livery and BACK retain both stock insets");
Near(HangarBottomOptions.SlotScale(1244f, 8, 6f, 16f, 1600f), 1186f / 1600f, "Overflow shrinks all slots proportionally");
Near(HangarBottomOptions.SlotScale(1244f, 4, 6f, 16f, 1000f), 1f, "Slots retain stock widths when they fit");
Near(HangarBottomOptions.SlotScale(10f, 4, 6f, 16f, 1000f), 0f, "Slot shrink never returns negative widths");
var parentSpan = new HangarBottomOptions.Span(-960f, 960f);
var stockX = HangarBottomOptions.Horizontal.Fit(new HangarBottomOptions.Span(-960f, -677f), parentSpan, 0f, 0f, 0.5f, 1f);
var widenedX = HangarBottomOptions.Horizontal.Fit(HangarBottomOptions.LeftColumn(-960f, 380f), parentSpan, 0f, 0f, 0.5f, 1f);
Expect(widenedX.WithVertical(-44f, 220f) == (190f, -44f, 380f, 220f) &&
    stockX.WithVertical(-44f, 220f) == (141.5f, -44f, 283f, 220f), true,
    "The captured horizontal layout restores stock geometry without changing live Y values");
var stretchedX = HangarBottomOptions.Horizontal.Fit(new HangarBottomOptions.Span(-574f, 676f),
    parentSpan, 0f, 1f, 0.5f, 1f);
Expect(stretchedX.WithVertical(0f, 118f) == (51f, 0f, -670f, 118f), true,
    "The middle uses its existing stretch anchors and stock height");
Expect(HangarBottomOptions.PresetFit(73f) == (73f, 25f, true) &&
    HangarBottomOptions.PresetFit(48f) == (48f, 20f, false) &&
    HangarBottomOptions.PresetFit(-5f) == (0f, 0f, false), true,
    "Presets fit above BACK and drop the hint in tighter layouts");
Expect(Enum.TryParse("Popup", out WeaponPickerStyle popupStyle) && popupStyle == WeaponPickerStyle.Popup &&
    Enum.TryParse("FullBrowser", out WeaponPickerStyle browserStyle) && browserStyle == WeaponPickerStyle.FullBrowser,
    true, "Both weapon picker styles parse by their config names");
foreach (bool markersOnly in new[] { false, true })
    foreach (bool picker in new[] { false, true })
        foreach (WeaponPickerStyle style in Enum.GetValues<WeaponPickerStyle>())
            Expect(WeaponPickerOptions.HideStockInfo(markersOnly, picker, style),
                markersOnly && picker && style == WeaponPickerStyle.FullBrowser, $"Stock info rule for markers={markersOnly}, picker={picker}, {style}");
Expect(WeaponPickerOptions.CardColumns(100f) == 1 && WeaponPickerOptions.CardColumns(317f) == 1 &&
    WeaponPickerOptions.CardColumns(318f) == 2 && WeaponPickerOptions.CardColumns(690f) == 4,
    true, "Browser fits cards and gaps without requiring two columns on narrow screens");
PylonCopyRules.Offer Rack(int ammo, bool exact = false, bool same = true) => new(exact, same, ammo);
Expect(PylonCopyRules.Best(new[] { Rack(0, same: false), Rack(1), Rack(3, exact: true) }, 3, snap: true) == 2 &&
    PylonCopyRules.Best(new[] { Rack(1), Rack(2) }, 3, snap: true) == 1 &&
    PylonCopyRules.Best(new[] { Rack(4), Rack(2) }, 3, snap: true) == 1 &&
    PylonCopyRules.Best(new[] { Rack(6) }, 3, snap: true) == 0, true, "Snap takes the same rack, then the closest, smaller on a tie");
Expect(PylonCopyRules.Best(new[] { Rack(3), Rack(2) }, 3, snap: false) == -1 &&
    PylonCopyRules.Best(new[] { Rack(3, same: false), Rack(0) }, 3, snap: true) == -1 &&
    PylonCopyRules.Best(Array.Empty<PylonCopyRules.Offer>(), 3, snap: true) == -1, true, "Without snap only the same rack fits");
{
    object a = new(), b = new();
    int[] Drop(int[] choices, object?[] racks, bool[] loaded, byte[]?[] blockers)
    {
        PylonCopyRules.Restrict(choices, new[] { 0, 1, 1, 3 }, racks!, loaded, blockers!);
        return choices;
    }
    var none = new byte[]?[4];
    Expect(Drop(new[] { 5, 5, 5, 5 }, new[] { a, a, a, b }, new bool[4], none).SequenceEqual(new[] { 5, 5, 5, 5 }) &&
        Drop(new[] { 5, 5, -1, 5 }, new[] { a, a, null, a }, new bool[4], none)[1] == -1 &&
        Drop(new[] { 5, 5, 5, 5 }, new[] { a, a, b, a }, new bool[4], none)[1] == -1, true, "A linked pair needs the same rack on both sides");
    Expect(Drop(new[] { 5, 5, 5, 5 }, new[] { a, a, a, a }, new[] { true, false, false, false }, new byte[]?[] { new byte[] { 3 }, null, null, null })
        .SequenceEqual(new[] { 5, 5, 5, -1 }) &&
        Drop(new[] { 5, 5, 5, 5 }, new[] { a, a, a, a }, new bool[4], new byte[]?[] { new byte[] { 3, 9 }, null, null, null })[3] == 5, true,
        "A drop never pushes a weapon off another pylon");
}
{
    // Empty pylons are null. Two separate arrays, as after loading a saved preset.
    PresetData Loaded(params string?[] weapons) => new() { Weapons = weapons!, Fuel = 0.5f };
    Expect(LoadoutPresets.Matches(Loaded(null, "a", null), Loaded(null, "a", null)) &&
        !LoadoutPresets.Matches(Loaded(null, "a"), Loaded("a", null)) && !LoadoutPresets.Matches(Loaded("a"), Loaded("a", null)),
        true, "Presets with empty pylons compare safely");
    var keys = new List<string> { "Builtin:0", "Builtin:1", "Workshop:9" };
    var labels = new List<string> { "Grey", "Desert", "Shark (workshop)" };
    var group = new AircraftPresets();
    LoadoutPresets.ToggleLivery(group, 1, keys, labels);
    LoadoutPresets.ToggleLivery(group, 2, keys, labels);
    var file = new PresetFile();
    file.Aircraft["jet"] = group;
    using var stream = new MemoryStream();
    LoadoutPresets.Write(stream, file);
    stream.Position = 0;
    Expect(LoadoutPresets.Read(stream, out PresetFile read) &&
        LoadoutPresets.FavouriteLiveries(read.Aircraft["jet"].Liveries, keys, labels).SetEquals(new[] { 1, 2 }) &&
        LoadoutPresets.FavouriteLiveries(read.Aircraft["jet"].Liveries, new[] { "Builtin:0", "Builtin:1" }, new[] { "Desert", "Grey" })
            .SetEquals(new[] { 0 }) && LoadoutPresets.FavouriteLiveries(null, keys, labels).Count == 0, true,
        "Favourite liveries are saved and follow their name when the game reorders them");
    LoadoutPresets.ToggleLivery(group, 1, keys, labels);
    LoadoutPresets.ToggleLivery(group, 2, keys, labels);
    Expect(group.Liveries == null, true, "Unstarring removes a favourite livery");
    int First(int n) => 0;
    Expect(LiveryPickerOptions.Random(new[] { 1, 2 }, 1, First) == 2 && LiveryPickerOptions.Random(new[] { 1 }, 1, First) == 1 &&
        LiveryPickerOptions.Random(new[] { 1 }, 0, First) == 1 && LiveryPickerOptions.Shuffle(new[] { 2 }, 3, 1, First) == 2 &&
        LiveryPickerOptions.Shuffle(new[] { 2 }, 3, 2, First) == 0 && LiveryPickerOptions.Shuffle(Array.Empty<int>(), 1, 0, First) == 0,
        true, "Random liveries change whenever they can and prefer favourites");
}
var cardCells = WeaponPickerOptions.CardCells(new[]
{
    (0, WeaponSection.Empty), (1, WeaponSection.Favourites), (2, WeaponSection.Favourites), (3, WeaponSection.Favourites),
    (4, WeaponSection.Standard), (5, WeaponSection.All), (6, WeaponSection.All)
}, 2);
Expect(cardCells.SequenceEqual(new[] { (0, 0), (1, 0), (1, 1), (2, 0), (3, 0), (4, 0), (4, 1) }),
    true, "Browser cards start fresh rows at section boundaries");
Expect(WeaponPickerOptions.MoveCard(cardCells, 1, 1, 0) == 2 &&
    WeaponPickerOptions.MoveCard(cardCells, 2, 1, 0) == 2 && WeaponPickerOptions.MoveCard(cardCells, 1, -1, 0) == 1,
    true, "Browser left and right stay on the current row");
Expect(WeaponPickerOptions.MoveCard(cardCells, 2, 0, 1) == 3 &&
    WeaponPickerOptions.MoveCard(cardCells, 2, 0, -1) == 0 && WeaponPickerOptions.MoveCard(cardCells, 4, 0, -2) == 1,
    true, "Browser vertical movement skips headers and uses the nearest column on partial rows");
Expect(WeaponPickerOptions.MoveCard(cardCells, 0, 0, 7) == 5 &&
    WeaponPickerOptions.MoveCard(cardCells, -1, 0, -1) == 6 &&
    WeaponPickerOptions.MoveCard(Array.Empty<(int, int)>(), -1, 0, 1) == -1,
    true, "Browser navigation clamps page movement and handles an unset or empty cursor");
Expect(WeaponPickerOptions.PanelHeight(200, 1f) <= WeaponPickerOptions.MaxHeight, true, "A long weapon list caps its height and scrolls");
Expect(LiveryPickerOptions.Classify(0) == LiveryTab.Official &&
    LiveryPickerOptions.Classify(1) == LiveryTab.Custom &&
    LiveryPickerOptions.Classify(2) == LiveryTab.Workshop &&
    LiveryPickerOptions.Classify(99) == LiveryTab.All, true, "Livery source tabs match the game key types");
var liveryEntries = new[]
{
    (LiveryPickerOptions.SearchKey("Série bleue"), LiveryTab.Workshop),
    (LiveryPickerOptions.SearchKey("ÉtÉ"), LiveryTab.Official),
    (LiveryPickerOptions.SearchKey("Bleu pâle"), LiveryTab.Custom),
    (LiveryPickerOptions.SearchKey("Étoile"), LiveryTab.Official),
    (LiveryPickerOptions.SearchKey("De\u0301sert"), LiveryTab.Workshop),
};
Expect(LiveryPickerOptions.Counts(liveryEntries).SequenceEqual(new[] { 2, 2, 1 }) &&
    LiveryPickerOptions.Counts(liveryEntries.Take(1).ToArray()).SequenceEqual(new[] { 0, 1, 0 }),
    true, "Livery tab counts include zero-entry tabs so the view can omit them");
var visibleLiveries = new List<int>();
LiveryPickerOptions.Filter(liveryEntries, LiveryTab.All, "", visibleLiveries);
Expect(visibleLiveries.SequenceEqual(new[] { 1, 3, 0, 4, 2 }), true,
    "ALL groups Official, Workshop and Custom in stock order within each group");
var starred = new HashSet<int> { 4 };
var starredShown = new List<int>();
LiveryPickerOptions.Filter(liveryEntries, LiveryTab.All, "", starredShown, starred);
Expect(starredShown[0] == 4 && starredShown.Count == 5 && starredShown.Distinct().Count() == 5, true, "Favourite liveries come first, once");
LiveryPickerOptions.Filter(liveryEntries, LiveryTab.Favourites, "", starredShown, starred);
Expect(starredShown.SequenceEqual(new[] { 4 }), true, "The favourites tab lists only favourites");
LiveryPickerOptions.Filter(liveryEntries, LiveryTab.Workshop, "", starredShown, starred);
Expect(starredShown.Contains(4), true, "Source tabs keep their favourites");
int liveryCursor = LiveryPickerOptions.Move(1, visibleLiveries.Count, 1, home: false, end: false);
Expect(LiveryPickerOptions.StockIndex(visibleLiveries, liveryCursor) == 0 &&
    LiveryPickerOptions.StockIndex(visibleLiveries, visibleLiveries.IndexOf(3)) == 3, true,
    "Crossing a header selects the next row and returns its original dropdown index");
Expect(LiveryPickerOptions.Move(2, visibleLiveries.Count, 0, home: true, end: false) == 0 &&
    LiveryPickerOptions.Move(2, visibleLiveries.Count, 0, home: false, end: true) == 4 &&
    LiveryPickerOptions.Move(2, visibleLiveries.Count, 8, home: false, end: false) == 4 &&
    LiveryPickerOptions.Move(2, visibleLiveries.Count, -8, home: false, end: false) == 0,
    true, "Home, End and page navigation clamp to actual livery rows");
LiveryPickerOptions.Filter(liveryEntries, LiveryTab.All, LiveryPickerOptions.SearchKey("desert"), visibleLiveries);
Expect(visibleLiveries.SequenceEqual(new[] { 4 }), true, "Live search matches decomposed accents, case and substrings");
LiveryPickerOptions.Filter(liveryEntries, LiveryTab.Workshop, LiveryPickerOptions.SearchKey("BLEU"), visibleLiveries);
Expect(visibleLiveries.SequenceEqual(new[] { 0 }), true, "Search is constrained to the active livery source tab");
LiveryPickerOptions.Filter(liveryEntries, LiveryTab.Custom, LiveryPickerOptions.SearchKey("etoile"), visibleLiveries);
Expect(visibleLiveries.Count == 0 && LiveryPickerOptions.StockIndex(visibleLiveries, 0) == -1 &&
    LiveryPickerOptions.Move(-1, visibleLiveries.Count, 8, home: false, end: false) == -1,
    true, "An empty result list has no selectable stock index");
Expect(PylonLayout.DefaultStyle == WeaponSlotStyle.Hybrid, true, "Weapon slots default to Hybrid");
Expect(PylonLayout.DefaultLabelStyle == PylonLabelStyle.NearPylons &&
    Enum.TryParse("BesideAircraft", true, out PylonLabelStyle labelStyle) && labelStyle == PylonLabelStyle.BesideAircraft,
    true, "Near pylons is the default and columns remain available");
Expect(PylonLayout.Side(35f, 2f, 1f, PylonSide.None) == PylonSide.Right &&
    PylonLayout.Side(22f, 2f, 1f, PylonSide.Right) == PylonSide.Right &&
    PylonLayout.Side(12f, -4f, 1f, PylonSide.Above) == PylonSide.Above &&
    PylonLayout.Side(12f, -15f, 1f, PylonSide.Above) == PylonSide.Below,
    true, "Pylon labels hold side and vertical choices through their centre dead bands");
var nearSafe = new PylonLayout.Box(100f, 80f, 720f, 480f);
var nearObstacles = new[]
{
    new PylonLayout.Box(430f, 240f, 26f, 26f),
    new PylonLayout.Box(470f, 270f, 24f, 24f),
    new PylonLayout.Box(530f, 160f, 94f, 118f),
};
var nearPlaced = new List<PylonLayout.Box>();
var nearRepeat = new List<PylonLayout.Box>();
var rightSafe = PylonLayout.OnSide(nearSafe, 443f, 253f, 13f, PylonSide.Right);
Near(rightSafe.X, 456f, "Right callout placement reserves clearance from the anchor");
var denseDesired = PylonLayout.Near(443f, 253f, 120f, 34f, 54f, PylonSide.Right);
for (int i = 0; i < 12; i++)
{
    bool fit = PylonLayout.TryNear(denseDesired, rightSafe, nearObstacles, nearPlaced, 4f, out var first);
    bool repeat = PylonLayout.TryNear(denseDesired, rightSafe, nearObstacles, nearRepeat, 4f, out var second);
    Expect(fit && repeat && PylonLayout.Fits(first, rightSafe, nearObstacles, nearPlaced, 4f),
        true, "A dense callout avoids labels, UI obstacles and marker dots");
    Expect(first.X == second.X && first.Y == second.Y, true, "Near-pylon placement is deterministic");
    if (fit) nearPlaced.Add(first);
    if (repeat) nearRepeat.Add(second);
}
Expect(PylonLayout.TryNear(new PylonLayout.Box(-1000f, 1200f, 120f, 34f), nearSafe,
    Array.Empty<PylonLayout.Box>(), Array.Empty<PylonLayout.Box>(), 4f, out var nearClamped) &&
    nearClamped.X == nearSafe.X && nearClamped.Top == nearSafe.Top, true, "Callouts clamp to the visible safe area");
var nearSmooth = PylonLayout.Damp(new PylonLayout.Box(0f, 0f, 120f, 34f),
    new PylonLayout.Box(80f, 40f, 120f, 34f), 0.08f);
Expect(nearSmooth.X > 45f && nearSmooth.X < 55f, true, "Damping follows a new label position without an immediate jump");
Expect(Enum.TryParse("PylonMarkersOnly", true, out WeaponSlotStyle slotsStyle) &&
    PylonLayout.Effective(slotsStyle, picker: true, available: true) == WeaponSlotStyle.PylonMarkersOnly &&
    PylonLayout.Effective(slotsStyle, picker: false, available: true) == WeaponSlotStyle.Hybrid,
    true, "Markers-only keeps the stock bar if the picker is disabled");
Expect(PylonLayout.Effective(WeaponSlotStyle.Hybrid, picker: true, available: false) == WeaponSlotStyle.BottomBar &&
    PylonLayout.Effective((WeaponSlotStyle)99, picker: true, available: true) == WeaponSlotStyle.BottomBar,
    true, "Unavailable or invalid marker styles use the stock bar");
Expect(PylonLayout.State(false, false) == PylonState.Empty && PylonLayout.State(true, false) == PylonState.Loaded &&
    PylonLayout.State(false, true) == PylonState.Blocked && PylonLayout.State(true, true) == PylonState.Blocked,
    true, "Pylon blockage takes precedence over whether the hardpoint is loaded");
Expect(PylonLayout.IsLeft(399f, 400f) && !PylonLayout.IsLeft(400f, 400f) && !PylonLayout.IsLeft(700f, 400f),
    true, "Callouts split at the aircraft's projected centre");
float[] pylonY = { -30f, 31f, 31f, 33f, 300f };
float[] placedY = new float[pylonY.Length];
PylonLayout.Arrange(pylonY, placedY, pylonY.Length, 15f, 120f, 24f);
Expect(placedY.SequenceEqual(new[] { 15f, 39f, 63f, 87f, 120f }), true,
    "Pylon labels keep marker order, minimum pitch and screen bounds even when clustered");
PylonLayout.Arrange(new[] { 190f, 200f, 205f }, placedY, 3, 40f, 160f, 30f);
Expect(placedY.Take(3).SequenceEqual(new[] { 100f, 130f, 160f }), true,
    "A cluster at the top is moved down starting with the lowest marker");
Near(PylonLayout.PlateHeight(116f, 5, 38f, 4f), 20f, "Crowded columns shrink plates before violating their spacing");
Near(PylonLayout.PlateHeight(240f, 3, 38f, 4f), 38f, "Spacious columns keep the nominal plate size");
var sections = WeaponPickerOptions.Sections(new[] { 0, 1, 2, 3, 4, 5 },
    new[] { (true, false, false), (false, false, false), (false, false, true), (false, true, true),
        (false, false, false), (false, false, true) });
Expect(sections.SequenceEqual(new[]
{
    (0, WeaponSection.Empty), (3, WeaponSection.Favourites), (2, WeaponSection.Standard),
    (5, WeaponSection.Standard), (1, WeaponSection.All), (4, WeaponSection.All),
}), true, "Picker sections keep stock order and a favourite that is also standard appears only once");
int afterEmpty = WeaponPickerOptions.Step(0, 1, sections.Count);
Expect(sections.ElementAtOrDefault(afterEmpty) == (3, WeaponSection.Favourites), true,
    "Cursor advances directly to the next weapon across a section header");
Expect(WeaponPickerOptions.Sections(new[] { 0, 2 }, new[] { (true, false, false), (false, true, false), (false, false, true) })
    .SequenceEqual(new[] { (0, WeaponSection.Empty), (2, WeaponSection.Standard) }), true,
    "Picker filters leave no header for a section without surviving weapons");

try
{
    var preset = new PresetData { Weapons = new[] { "gun", null!, "pod" }, Fuel = 0.7f,
        LiveryKey = "Workshop:42", LiveryLabel = "Test skin" };
    var file = new PresetFile();
    file.Aircraft["airframe"] = new AircraftPresets { LastUsed = preset, Named = new() { ["Config"] = preset } };
    file.Favourites.Add("pod");
    using var json = new MemoryStream();
    LoadoutPresets.Write(json, file);
    json.Position = 0;
    bool decoded = LoadoutPresets.Read(json, out PresetFile reloaded);
    Expect(decoded && reloaded.Favourites.SequenceEqual(new[] { "pod" }) &&
        reloaded.Aircraft.TryGetValue("airframe", out AircraftPresets? group) &&
        group.Named.TryGetValue("Config", out PresetData? cfg) &&
        LoadoutPresets.Matches(group.LastUsed, preset) && LoadoutPresets.Matches(cfg, preset), true,
        "Preset JSON round-trips named presets, Last used, empty slots, liveries and favourites");
    using var corrupt = new MemoryStream(System.Text.Encoding.UTF8.GetBytes("{broken"));
    Expect(!LoadoutPresets.Read(corrupt, out PresetFile recovered) && recovered.Aircraft.Count == 0 &&
        recovered.Favourites.Count == 0, true, "A corrupt preset file yields an empty store");
    Expect(LoadoutPresets.Name(" last USED ") == "" && LoadoutPresets.Name(" Patrol ") == "Patrol" &&
        LoadoutPresets.LastUsedName == "LAST USED", true, "Last used is reserved separately from saved names");
    Expect(LoadoutPresets.ResolveLivery(preset, new[] { "Workshop:42" }, new[] { "Renamed" }) == 0 &&
        LoadoutPresets.ResolveLivery(preset, new[] { "AppData:other" }, new[] { "Other" }) == -1 &&
        LoadoutPresets.ResolveLivery(preset, new[] { "AppData:import" }, new[] { "Test skin" }) == 0,
        true, "Livery resolution prefers stable ID, falls back to label, or leaves the current livery");
    var reordered = new PresetData { LiveryKey = "Builtin:0", LiveryLabel = "Blue" };
    Expect(LoadoutPresets.ResolveLivery(reordered, new[] { "Builtin:0", "Builtin:1" }, new[] { "Red", "Blue" }) == 1,
        true, "Built-in livery renumbering falls back to its saved label");

    IReadOnlyList<string>[] offered = { new[] { "", "gun", "pod" }, new[] { "", "pod" }, new[] { "", "tank" } };
    IReadOnlyList<byte>[] blockers = { Array.Empty<byte>(), Array.Empty<byte>(), new byte[] { 0 } };
    var plan = LoadoutPresets.Plan(new[] { "gun", "unavailable", "tank" }, offered, new[] { 0, 0, 0 },
        new[] { "pod", "pod", "" }, blockers, new[] { false, true, false });
    Expect(plan.Choices.SequenceEqual(new[] { 1, 0, 0 }) && plan.Missing.SequenceEqual(new[] { false, true, true }) &&
        plan.ClearFirst.SequenceEqual(new[] { false, true, false }) && plan.SplitPair.SequenceEqual(new[] { true, false, false }),
        true, "A missing or blocked weapon maps to Empty, splitting the symmetry pair as needed");
    var split = LoadoutPresets.Plan(new[] { "gun", "pod" }, offered, new[] { 0, 0, 0 },
        new[] { "pod", "pod", "" }, blockers, new[] { false, true, false });
    Expect(split.Choices.SequenceEqual(new[] { 1, 1, 0 }) && split.SplitPair.FirstOrDefault(),
        true, "A split pair keeps two different offered mounts");
    var linked = LoadoutPresets.Plan(new[] { "pod", "pod" }, offered, new[] { 0, 0, 0 },
        new[] { "", "", "" }, blockers, new[] { false, true, false });
    Expect(linked.Choices.SequenceEqual(new[] { 2, 1, 0 }) && !linked.SplitPair.Any(value => value),
        true, "A linked pair matches by mount key even when dropdown indices differ");
    var clearBlocker = LoadoutPresets.Plan(new[] { "", "", "tank" }, offered, new[] { 0, 0, 0 },
        new[] { "pod", "pod", "" }, blockers, new[] { false, true, false });
    Expect(clearBlocker.ClearFirst.SequenceEqual(new[] { true, true, false }) && clearBlocker.Choices.SequenceEqual(new[] { 0, 0, 1 }),
        true, "Already loaded blockers are cleared before selecting a newly legal slot");
}
catch (Exception error)
{
    Fail($"Preset tests could not complete: {error.Message}");
}
Expect(HangarListOptions.EffectiveStyle(HangarListStyle.SideListRank, false, true) == HangarListStyle.SideListRank, true, "Side list by rank builds on the stock inventory");
Expect(HangarListOptions.EffectiveStyle(HangarListStyle.SideListRank, true, true) == HangarListStyle.Vanilla, true, "New Loadouts takes priority over the side list");
var ranked = HangarListOptions.ByRank(new[] { ("NIMROD", 3), ("B-2", 0), ("A6M2", 3), ("CI-22", 0), ("F-99", 1) }, r => r.Item2);
Expect(string.Join(",", ranked.Select(r => r.Item1)) == "B-2,CI-22,F-99,NIMROD,A6M2", true, "Side list groups by rank and keeps the game's order within a rank");
Expect(HangarListOptions.SideBottom <= 862f, true, "The docked side list ends at the top of the livery and loadout bar at 1080p");
Expect(HangarListOptions.SideBottom - HangarListOptions.SideListTop - HangarListOptions.SideFooter >= 12 * HangarListOptions.SideRow, true, "The docked side list shows at least a dozen rows at 1080p");
Expect(HangarListOptions.SideName("CI-22 Cricket", "CI-22") == "Cricket", true, "Side list drops a code already shown before the name");
Expect(HangarListOptions.SideName("Hawker Nimrod Mk I", "NIMROD") == "Hawker Nimrod Mk I", true, "Side list keeps names that don't start with the code");
Expect(HangarListOptions.SideName("GA-25X", "GA-25X") == "", true, "Side list hides a name equal to the code");
foreach (var (width, height, items, columns, rows) in new[]
{
    (635f, 1080f, 41, 13, 4), (635f, 1080f, 80, 13, 7),
    (846.67f, 1440f, 41, 13, 4), (846.67f, 1440f, 80, 13, 7),
    (1270f, 2160f, 41, 13, 4), (1270f, 2160f, 80, 13, 7),
})
{
    var grid = HangarListOptions.Grid(width, height, items);
    Expect(grid.Columns == columns && grid.Rows == rows, true, $"Hangar fits {items} tiles in {columns} columns and {rows} rows at {width} px");
    float scale = height / 1080f;
    Expect(grid.PanelWidth <= width, true, "The hangar grid stays within the top bar");
    Near(MathF.Round(grid.PanelWidth, 2), MathF.Round(635f * scale, 2), "The panel width follows the reference width");
    Near(MathF.Round(grid.PanelHeight, 2), MathF.Round(175f * scale, 2), "The panel stops at three visible rows");
    Expect(grid.CellWidth / scale >= 44f && grid.CellWidth / scale <= 48f, true, "Tiles use a compact reference width");
    Near(MathF.Round(grid.ContentHeight, 2), MathF.Round((rows * 48f - 3f) * scale, 2), "Scroll content covers the complete final row");
}
var smallGrid = HangarListOptions.Grid(420f, 1080f, 5);
Expect(smallGrid.Columns == 8 && smallGrid.PanelWidth == 420f && smallGrid.PanelHeight == 79f,
    true, "A narrow top bar and short search results use fewer columns and one visible row");
var emptyGrid = HangarListOptions.Grid(635f, 1080f, 0);
Expect(emptyGrid.Rows == 0 && emptyGrid.ContentHeight == 0f && emptyGrid.PanelHeight == 79f,
    true, "An empty search keeps its header and a compact empty area");
Expect(HangarListOptions.Move(-1, 1, 0, 3, 13) == 0, true, "Directional input seeds the first match when selection is filtered out");
Expect(HangarListOptions.Move(-1, 1, 0, 0, 13) == -1, true, "Directional input has no target in empty results");
Near(HangarListOptions.WheelPosition(1f, -1f, 48f, 192f), 0.75f, "Wheel down moves from the top toward the bottom");
Near(HangarListOptions.WheelPosition(0.75f, 2f, 48f, 192f), 1f, "Wheel up clamps at the top");
Near(HangarListOptions.WheelPosition(1f, -1f, 48f, 0f), 1f, "A list that fits does not move");
Expect(HangarListOptions.Neighbor(3, 1, 0, 14, 4) == -1, true, "Right at the end of a row does not wrap");
Expect(HangarListOptions.Neighbor(7, 0, 1, 10, 4) == 9, true, "Down into a shorter row lands on the last visible tile");
Expect(HangarListOptions.Neighbor(9, 0, -1, 10, 4) == 5, true, "Up follows the same visible column");

Expect(MenuLayout.DefaultStyle == MenuStyle.BottomBar, true, "Bottom bar is the default title menu style");
Expect(MenuLayout.DefaultSide == MenuSide.Left, true, "The main menu defaults to the left side");
Expect(MenuLayout.DefaultTips == MenuTips.AutoHide, true, "The default tips mode is Auto Hide");
Expect(MenuLayout.DefaultNews == MenuNews.Compact, true, "The default news mode is Compact");
Expect(MenuLayout.DefaultLogo == MenuLogo.Shown, true, "The default logo mode is Shown");
Expect(MenuLayout.DefaultAccent == MenuAccent.Green, true, "The default Side Rail accent is Green");
Expect(MenuLayout.StyleChange(null, MenuStyle.Vanilla, true) == MenuStyleChange.None, true, "Vanilla leaves the stock menu alone");
Expect(MenuLayout.StyleChange(null, MenuLayout.DefaultStyle, true) == MenuStyleChange.Build, true,
    "The default Bottom bar is built on a fresh title screen");
Expect(MenuLayout.StyleChange(null, MenuStyle.SideRail, true) == MenuStyleChange.Build, true,
    "A saved Side rail builds immediately on a fresh title screen");
Expect(MenuLayout.StyleChange(null, MenuStyle.SideRail, false) == MenuStyleChange.None, true,
    "A fresh title waits for game startup and modal readiness");
Expect(MenuLayout.StyleChange(MenuStyle.SideRail, MenuStyle.SideRail, true) == MenuStyleChange.None, true, "The active style is not rebuilt");
Expect(MenuLayout.StyleChange(MenuStyle.SideRail, MenuStyle.MinimalCorner, false) == MenuStyleChange.None, true, "A style switch waits until the title is ready and the modal closes");
Expect((int)MenuStyle.MinimalCorner == 2 && (int)MenuStyle.BottomBar == 3, true, "Bottom bar appends to the existing config values");
foreach (MenuStyle from in Enum.GetValues<MenuStyle>())
foreach (MenuStyle to in Enum.GetValues<MenuStyle>())
{
    if (from == to) continue;
    var firstChange = from == MenuStyle.Vanilla ? MenuStyleChange.Build : MenuStyleChange.Restore;
    MenuStyle? built = from == MenuStyle.Vanilla ? null : from;
    Expect(MenuLayout.StyleChange(built, to, true) == firstChange, true,
        $"The transition from {from} to {to} starts with the correct build or restore step");
    for (int frame = 0; frame < 2; frame++)
        built = MenuLayout.StyleChange(built, to, true) switch
        {
            MenuStyleChange.Restore => null,
            MenuStyleChange.Build => to,
            _ => built,
        };
    Expect((built ?? MenuStyle.Vanilla) == to && MenuLayout.StyleChange(built, to, true) == MenuStyleChange.None, true,
        $"The transition from {from} to {to} settles after at most two frames");
}

Expect(MenuLayout.StyleChange(null, MenuStyle.Vanilla, true, MenuSide.Left, MenuSide.Right) == MenuStyleChange.None,
    true, "Changing the menu side leaves Vanilla alone");
foreach (var (style, inset, width) in new[]
{
    (MenuStyle.SideRail, 0f, 320f),
    (MenuStyle.MinimalCorner, 44f, 290f),
    (MenuStyle.BottomBar, 44f, 120f),
})
{
    Expect(MenuLayout.StyleChange(style, style, false, MenuSide.Left, MenuSide.Right) == MenuStyleChange.None,
        true, $"{style} waits until the settings modal closes before moving");
    foreach (MenuSide side in Enum.GetValues<MenuSide>())
    {
        MenuSide other = side == MenuSide.Right ? MenuSide.Left : MenuSide.Right;
        Expect(MenuLayout.StyleChange(style, style, true, other, side) == MenuStyleChange.Restore &&
            MenuLayout.StyleChange(null, style, true, other, side) == MenuStyleChange.Build &&
            MenuLayout.StyleChange(style, style, true, side, side) == MenuStyleChange.None,
            true, $"{style} restores then builds live on the {side}");

        bool right = side == MenuSide.Right;
        const float canvas = 1920f;
        float anchor = MenuLayout.AnchorX(0f, right), pivot = MenuLayout.AnchorX(0f, right);
        float leftEdge = canvas * anchor + MenuLayout.OffsetX(inset, right) - width * pivot;
        Near(leftEdge, right ? canvas - inset - width : inset, $"{style} keeps the inset from the {side} edge");
        float footer = canvas * MenuLayout.AnchorX(1f, right) + MenuLayout.OffsetX(-35f, right);
        Near(footer, right ? 35f : canvas - 35f, $"{style} mirrors its opposite-side footer anchor");

        if (style == MenuStyle.BottomBar)
        {
            const int first = 1, quit = 5, end = 6;
            Expect(MenuLayout.BarNeighbor(first, first, end, left: right, mirrored: right) == first + 1 &&
                MenuLayout.BarNeighbor(first, first, end, left: !right, mirrored: right) == -1 &&
                MenuLayout.BarNeighbor(quit, first, end, left: !right, mirrored: right) == quit - 1 &&
                MenuLayout.BarNeighbor(quit, first, end, left: right, mirrored: right) == -1,
                true, $"On the {side}, Bottom bar navigates inward from the first item toward Quit");
        }
        else
        {
            Expect(MenuLayout.NavigationIndex(1, 6, backwards: false) == 2 &&
                MenuLayout.NavigationIndex(1, 6, backwards: right, mirrored: right) == 2 &&
                MenuLayout.NavigationIndex(1, 6, backwards: !right, mirrored: right) == 0,
                true, $"{style} on the {side} keeps top-to-bottom order and mirrors horizontal navigation");
        }
    }
}

// The video arrives while the logo is parented under the layout. Teardown first rescues
// the logo by appending it, then uses the original following sibling to place it.
var titleSiblings = new List<string> { "background", "video", "LeftPanel", "NewLogo" };
for (int switchCount = 0; switchCount < 3; switchCount++)
{
    int current = titleSiblings.IndexOf("NewLogo");
    int target = MenuLayout.IndexBefore(current, titleSiblings.IndexOf("LeftPanel"), titleSiblings.Count);
    titleSiblings.RemoveAt(current);
    titleSiblings.Insert(target, "NewLogo");
    Expect(titleSiblings.SequenceEqual(new[] { "background", "video", "NewLogo", "LeftPanel" }), true,
        "Restoring the title preserves the late video layer behind the logo and controls");
    titleSiblings.Remove("NewLogo");
    titleSiblings.Add("NewLogo");
}
Expect(MenuLayout.IndexBefore(1, 3, 5) == 2, true, "Moving forward accounts for removing the item first");
Expect(MenuLayout.IndexBefore(1, -1, 5) == 4, true, "A rescued last child returns to the end when its anchors are gone");
Expect(MenuLayout.ChooseFocus(false, false, false, false) == MenuFocus.Keep, true, "An idle mouse leaves the menu unselected");
Expect(MenuLayout.ChooseFocus(true, true, false, false) == MenuFocus.Hovered, true, "Moving onto a row transfers the existing selection");
Expect(MenuLayout.ChooseFocus(true, false, false, false) == MenuFocus.Keep, true, "A stationary pointer or moving off a row leaves selection alone");
Expect(MenuLayout.ChooseFocus(false, false, false, true) == MenuFocus.First, true, "Navigation input can seed an empty selection");
Expect(MenuLayout.ChooseFocus(true, false, false, true) == MenuFocus.Keep, true, "Navigation keeps an existing selection");
Expect(MenuLayout.ChooseFocus(false, false, true, false) == MenuFocus.LastHovered, true, "A background press restores the last valid mouse selection");
Expect(MenuLayout.ChooseFocus(false, true, true, true) == MenuFocus.Hovered, true, "A new mouse target takes priority over a fallback");
int resume = MenuLayout.ButtonOrder("Continue", "");
int load = MenuLayout.ButtonOrder("Load Save", "");
int missions = MenuLayout.ButtonOrder("SinglePlayerButton", "");
Expect(resume < load && load < missions, true, "Save buttons lead the PLAY group in Continue then Load Save order");
Expect(MenuLayout.ButtonOrder("SomeSaveButton", "Continue") == resume, true, "A button caption can identify a save clone");
Expect(MenuLayout.IsLanRoot("StartLanButtonRoot") && MenuLayout.IsLanRoot("JoinLanButtonRoot"), true, "Both LAN roots are detected");
Expect(MenuLayout.Section(MenuLayout.ButtonOrder("JoinLanButtonRoot", "")) == MenuSection.Play, true, "LAN belongs to PLAY");
Expect(MenuLayout.Section(MenuLayout.ButtonOrder("OtherName", "Mission Editor")) == MenuSection.Create, true, "Mission Editor belongs to CREATE");
Expect(MenuLayout.Section(MenuLayout.ButtonOrder("WorkshopButton", "")) == MenuSection.Create, true, "Workshop belongs to CREATE");
Expect(MenuLayout.Section(MenuLayout.ButtonOrder("SettingsButton", "")) == MenuSection.More, true, "Settings belongs to MORE");
Expect(MenuLayout.Section(MenuLayout.ButtonOrder("UnrecognizedModButton", "")) == MenuSection.More, true, "Unrecognized mod buttons stay visible in MORE");

void ExpectMenuOrder(string[] discovered, string[] expected, string description)
{
    string[] ordered = discovered.OrderBy(name => MenuLayout.ButtonOrder(name, "")).ToArray();
    Expect(ordered.SequenceEqual(expected), true, description);
    int groups = 0;
    foreach (string name in ordered)
        groups |= 1 << (int)MenuLayout.Section(MenuLayout.ButtonOrder(name, ""));
    Expect(MenuLayout.HasGroupGap(groups, MenuSection.Play), false, "No gap leads into PLAY");
    Expect(MenuLayout.HasGroupGap(groups, MenuSection.Create), true, "One gap before CREATE");
    Expect(MenuLayout.HasGroupGap(groups, MenuSection.More), true, "One gap before MORE");
    var dividerBefore = new List<string>();
    int? previous = null;
    foreach (string name in ordered)
    {
        int order = MenuLayout.ButtonOrder(name, "");
        if (MenuLayout.BarDividerBefore(previous, order)) dividerBefore.Add(name);
        previous = order;
    }
    if (MenuLayout.BarDividerBefore(previous, MenuLayout.QuitOrder)) dividerBefore.Add("QUIT");
    Expect(dividerBefore.SequenceEqual(new[] { "MissionEditorButton", "SettingsButton", "QUIT" }), true,
        "Bottom bar divides PLAY, CREATE, MORE and QUIT without splitting save or LAN rows");
}

ExpectMenuOrder(
    new[] { "SettingsButton", "MissionEditorButton", "MultiplayerButton", "SinglePlayerButton" },
    new[] { "SinglePlayerButton", "MultiplayerButton", "MissionEditorButton", "SettingsButton" },
    "Stock buttons retain PLAY, CREATE, MORE order");
ExpectMenuOrder(
    new[] { "SettingsButton", "Load Save", "JoinLanButtonRoot", "MissionEditorButton", "SinglePlayerButton",
        "MultiplayerButton", "StartLanButtonRoot", "Continue" },
    new[] { "Continue", "Load Save", "SinglePlayerButton", "MultiplayerButton", "StartLanButtonRoot",
        "JoinLanButtonRoot", "MissionEditorButton", "SettingsButton" },
    "Save and LAN buttons stay within PLAY in order");
ExpectMenuOrder(
    new[] { "SettingsButton", "MissionEditorButton", "MultiplayerButton", "SinglePlayerButton", "Load Save" },
    new[] { "Load Save", "SinglePlayerButton", "MultiplayerButton", "MissionEditorButton", "SettingsButton" },
    "Load Save leads PLAY when Continue is unavailable");
Expect(MenuLayout.HasGroupGap(0b101, MenuSection.Create), false, "An empty group does not leave a spacer");
Expect(MenuLayout.HasGroupGap(0b101, MenuSection.More), true, "Separated visible groups still have one spacer");
Expect(MenuLayout.HasGroupGap(0b100, MenuSection.More), false, "A lone visible group has no leading spacer");
Near(MenuLayout.GroupGap, 14f, "Minimal corner uses a fourteen-unit group gap");

const float barWidth = 1920f - 2f * 44f;
const int fullBar = 11, barDividers = 3;
var stockFit = MenuLayout.FitBar(barWidth, 7, barDividers, 780f, 740f, 700f);
Expect(stockFit.FontSize == 17, true, "Stock rows use the regular font");
Near(stockFit.Padding, 18f, "Stock rows use full padding");
var paddedFit = MenuLayout.FitBar(barWidth, fullBar, barDividers, 1450f, 1400f, 1350f);
Expect(paddedFit.FontSize == 17, true, "The full bar shrinks padding before reducing type");
Near(paddedFit.Padding, 14.5f, "The full bar uses the available padding");
var font16 = MenuLayout.FitBar(barWidth, fullBar, barDividers, 1555f, 1500f, 1450f);
Expect(font16.FontSize == 16, true, "The next measured type size is used at minimum padding");
Near(font16.Padding, 10f, "Once type shrinks padding remains at ten units");
var font15 = MenuLayout.FitBar(barWidth, fullBar, barDividers, 1600f, 1550f, 1500f);
Expect(font15.FontSize == 15, true, "Fifteen is the last available font size");
Near(font15.WidthScale, 1f, "A fitting font keeps full label widths");
var overflow = MenuLayout.FitBar(barWidth, fullBar, barDividers, 2100f, 2050f, 2000f);
Expect(overflow.FontSize == 15, true, "Oversize labels keep the minimum font size");
Near(2000f * overflow.WidthScale + 2f * fullBar * overflow.Padding + barDividers * MenuLayout.BarDividerWidth,
    barWidth, "Oversize labels use only the remaining cell space");
Near(MenuLayout.TipsAboveBar(72f, 20f, 80f, false, 82f, 119f), 68f, "Bottom bar tips clear the strip by sixteen units");
Near(MenuLayout.TipsAboveBar(72f, 20f, 80f, true, 82f, 119f), 107f, "Tips with the same horizontal span clear the version label");
Near(MenuLayout.TipsAboveBar(72f, 145f, 205f, true, 82f, 119f), 0f, "Tips already above the version label stay in place");

// Expand keeps the reference width and grows the logical height at narrower aspect ratios.
foreach (float height in new[] { 1080f, 1200f, 1440f })
{
    float bottom = -height / 2f;
    Near(MenuLayout.TipsSideShift(-916f, -626f, bottom + 90f, bottom + 510f,
        -640f, 640f, bottom + 60f, bottom + 140f), 30f, "Overlapping tips move right with clearance");
    Near(MenuLayout.TipsSideShift(626f, 916f, bottom + 90f, bottom + 510f,
        -640f, 640f, bottom + 60f, bottom + 140f, mirrored: true), -30f,
        "Overlapping tips move left by the same clearance when the list is mirrored");
    Near(MenuLayout.TipsSideShift(-916f, -626f, bottom + 90f, bottom + 510f,
        -600f, 600f, bottom + 60f, bottom + 140f), 0f, "Tips stay centred when horizontally clear");
    Near(MenuLayout.TipsSideShift(-916f, -626f, bottom + 90f, bottom + 510f,
        -640f, 640f, bottom + 20f, bottom + 80f), 0f, "Tips stay centred when below the last row");
}

Expect(MenuLayout.Reveal(true, true, true, true, true, true), false, "Hidden overrides reveal input");
Expect(MenuLayout.Reveal(false, false, false, false, false, false), true, "Shown stays visible without input");
Expect(MenuLayout.Reveal(false, true, false, false, false, false), false, "Auto Hide closes an idle panel");
Expect(MenuLayout.Reveal(false, true, true, false, false, false), true, "Gamepad reveals Auto Hide panels");
Expect(MenuLayout.Reveal(false, true, false, true, false, false), true, "The edge zone reveals the panel");
Expect(MenuLayout.Reveal(false, true, false, false, true, false), true, "Hover keeps the panel open");
Expect(MenuLayout.Reveal(false, true, false, false, false, true), true, "Expanded news stays open");

foreach (float scale in new[] { 0.5f, 1f, 1.5f })
{
    float barTop = 72f * scale;
    float zoneTop = barTop + 36f * scale;
    float hysteresis = 12f * scale;
    var restingTips = new MenuLayout.PanelBounds(400f * scale, 180f * scale, 900f * scale, 220f * scale);
    var tipsZone = new MenuLayout.PanelBounds(364f * scale, barTop, 936f * scale, zoneTop);

    bool TipsAt(bool shown, float y) =>
        MenuLayout.PointerRevealsPanel(shown, 500f * scale, y, restingTips, tipsZone, hysteresis, barTop);

    Expect(TipsAt(false, 36f * scale), false, "Hover over the bar never opens the tips");
    Expect(TipsAt(true, barTop - scale), false, "Moving into the bar closes the tips even within the hysteresis distance");
    Expect(TipsAt(false, barTop), true, "The reveal strip starts at the top of the bar");
    Expect(TipsAt(false, 200f * scale), true, "The fully shown tips rectangle can reveal the panel");
    Expect(TipsAt(true, zoneTop + 13f * scale), false, "Moving past the exit boundary closes the tips");

    bool shownAtEdge = false, shownInGap = true, hiddenInGap = false, shownBeyondGap = true;
    for (int frame = 0; frame < 20; frame++)
    {
        shownAtEdge = TipsAt(shownAtEdge, zoneTop);
        shownInGap = TipsAt(shownInGap, zoneTop + 8f * scale);
        hiddenInGap = TipsAt(hiddenInGap, zoneTop + 8f * scale);
        shownBeyondGap = TipsAt(shownBeyondGap, zoneTop + 13f * scale);
        Expect(shownAtEdge && shownInGap && !hiddenInGap && !shownBeyondGap, true,
            "A stationary pointer stays stable at the entry edge, within hysteresis, and beyond it");
    }
}

var restingLogo = new MenuLayout.PanelBounds(44f, 930f, 180f, 1036f);
var topZone = new MenuLayout.PanelBounds(float.NegativeInfinity, 1044f, 216f, float.PositiveInfinity);
Expect(MenuLayout.PointerRevealsPanel(false, 100f, 950f, restingLogo, topZone, 12f, float.NegativeInfinity),
    true, "Logo hover uses its resting rectangle");
Expect(MenuLayout.PointerRevealsPanel(true, 100f, 918f, restingLogo, topZone, 12f, float.NegativeInfinity),
    true, "Logo remains revealed at the hysteresis boundary");
var restingNews = new MenuLayout.PanelBounds(340f, 60f, 540f, 200f);
var stockBottomZone = new MenuLayout.PanelBounds(float.NegativeInfinity, float.NegativeInfinity, 576f, 36f);
Expect(MenuLayout.PointerRevealsPanel(false, 100f, 30f, restingNews, stockBottomZone, 12f, float.NegativeInfinity),
    true, "Bottom-left news retains the original screen-edge entry zone");

Near(MenuLayout.Slide(0f, true, 0.11f), 0.5f, "The slide reaches halfway on unscaled time");
Near(MenuLayout.Slide(0.5f, false, 0.055f), 0.25f, "A slide can reverse mid-animation");
Near(MenuLayout.Slide(0.9f, true, 1f), 1f, "A long frame clamps the panel fully shown");
Near(MenuLayout.Slide(0.1f, false, 1f), 0f, "A long frame clamps the panel fully hidden");
Near(MenuLayout.Ease(0.25f), 0.15625f, "The slide eases in near the edge");

string[] backgroundFiles = BackgroundPlayback.SortFiles(new[] { "z.WEBM", "README.txt", "B.JpG", "a.PNG", "movie.MP4", "C.jpeg", "c.gif" });
Expect(BackgroundPlayback.FolderStatus(true, 3, 1, 0) == "Found: 3 images, 1 video", true,
    "Background status counts the detected formats");
Expect(BackgroundPlayback.FolderStatus(true, 0, 0, 0) == "No files found — showing the stock background", true,
    "An empty folder shows the stock-background status");
Expect(BackgroundPlayback.FolderStatus(false, 3, 1, 1) == "Custom background is off", true,
    "The off status takes precedence over files and failures");
Expect(BackgroundPlayback.FolderStatus(true, 1, 2, 1) ==
    "Found: 1 image, 2 videos\n1 file could not be played — see the log", true,
    "Rejected backgrounds are reported separately from detected files");
Expect(BackgroundPlayback.FolderStatus(true, 0, 2, 2).Contains("2 files could not be played"), true,
    "The rejected count uses plural wording");
Expect(BackgroundPlayback.DefaultAudioOutput == BackgroundAudioOutput.Smooth, true, "Smooth audio output is the default");
Near(BackgroundPlayback.DirectVolume(0.75f, 0.75f), 0.5625f, "Direct audio multiplies the game's linear music and master gains");
Near(BackgroundPlayback.DirectVolume(0.75f, 0f), 0f, "Master volume zero mutes Direct audio");
Near(BackgroundPlayback.DirectVolume(0f, 0.75f), 0f, "Music volume zero mutes Direct audio");
Near(BackgroundPlayback.DirectVolume(0.5f, 0.8f, 0.5f), 0.2f, "Direct audio also respects global listener volume");
Near(BackgroundPlayback.DirectVolume(1.5f, 1.2f), 1f, "Out-of-range gains cannot amplify Direct audio");
Near(BackgroundPlayback.DirectVolume(float.NaN, 1f), 0f, "An invalid gain is silent");
Expect(BackgroundPlayback.SessionAction(false, false, "MainMenu") == BackgroundSessionAction.Wait,
    true, "The initial title waits for the game's Menu state");
Expect(BackgroundPlayback.SessionAction(false, true, "MainMenu") == BackgroundSessionAction.Continue,
    true, "A fresh title visit can start a playlist");
foreach (string scene in new[] { "MissionsMenu", "MultiplayerMenu", "MainMenu", "OtherMenu" })
    Expect(BackgroundPlayback.SessionAction(true, true, scene) == BackgroundSessionAction.Continue,
        true, $"Menu state keeps one background session through {scene}");
foreach (string scene in new[] { "Encyclopedia", "GameWorld" })
    Expect(BackgroundPlayback.SessionAction(true, true, scene) == BackgroundSessionAction.Stop,
        true, $"Entering {scene} releases playback even before the game state changes");
Expect(BackgroundPlayback.SessionAction(true, false, "MultiplayerMenu") == BackgroundSessionAction.Stop,
    true, "Starting a mission or leaving Menu state releases playback before the menu scene unloads");
Expect(backgroundFiles.SequenceEqual(new[] { "a.PNG", "B.JpG", "C.jpeg", "movie.MP4", "z.WEBM" }), true,
    "The folder scan filters and sorts images and videos case-insensitively");
Expect(BackgroundPlayback.Kind("movie.MP4") == BackgroundKind.Video && BackgroundPlayback.Kind("C.jpeg") == BackgroundKind.Image,
    true, "Mixed-case video and image extensions use the proper loader");
var emptyBackgrounds = new BackgroundPlaylist(Array.Empty<string>(), new System.Random(1));
Expect(BackgroundPlayback.PlayerDirectory("config-root") == System.IO.Path.Combine("config-root", "UIPlus", "Backgrounds") &&
    BackgroundPlayback.BundledDirectory("plugin-root") == System.IO.Path.Combine("plugin-root", "UIPlus", "Backgrounds") &&
    BackgroundPlayback.PlayerRelativeDirectory == "BepInEx/config/UIPlus/Backgrounds", true,
    "Player backgrounds use config storage and bundled media uses plugin storage");
var playerBackgrounds = BackgroundPlayback.SelectFiles(
    new[] { "player/z.webm", "player/B.jpg", "player/a.PNG", "player/A.png", "player/README.txt" },
    new[] { "plugin/title.mp4", "plugin/A.png", "plugin/old-custom.jpeg" });
Expect(playerBackgrounds.SequenceEqual(new[] { "player/A.png", "player/B.jpg", "player/z.webm" }), true,
    "Player media takes priority and duplicate names collapse case-insensitively in deterministic order");
var legacyBackgrounds = BackgroundPlayback.SelectFiles(new[] { "player/README.txt", "player/data.json" },
    new[] { "plugin/title.mp4", "plugin/old-custom.jpeg", "plugin/TITLE.MP4" });
Expect(legacyBackgrounds.SequenceEqual(new[] { "plugin/old-custom.jpeg", "plugin/TITLE.MP4" }), true,
    "An empty player playlist retains the shipped video and older plugin-folder custom files");
Expect(BackgroundPlayback.SelectFiles(Array.Empty<string>(), new[] { "plugin/README.md" }).Length == 0, true,
    "No supported media in either folder selects stock art");
Expect(BackgroundPlayback.SelectFiles(new[] { "player/only.png" }, Array.Empty<string>()).Single() == "player/only.png",
    true, "Player media works without a plugin media folder");
Expect(emptyBackgrounds.ShouldQueue(false) || emptyBackgrounds.TryNext("", out _), false, "An empty folder keeps the stock background");
var singleBackground = new BackgroundPlaylist(new[] { "only.mp4" }, new System.Random(1));
Expect(singleBackground.ShouldQueue(false) && singleBackground.TryNext("", out string only) && only == "only.mp4",
    true, "The only file is queued initially");
Expect(singleBackground.LoopsVideo && !singleBackground.ShouldQueue(true), true, "One video loops without a second decoder");
var singleStill = new BackgroundPlaylist(new[] { "only.png" }, new System.Random(1));
Expect(singleStill.ShouldQueue(false) && !singleStill.ShouldQueue(true), true, "One image stays static after loading");
var shuffled = new BackgroundPlaylist(backgroundFiles, new System.Random(25));
string previousBackground = "";
for (int round = 0; round < 4; round++)
{
    var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    for (int i = 0; i < backgroundFiles.Length; i++)
    {
        Expect(shuffled.TryNext(previousBackground, out string next) && next != previousBackground && seen.Add(next), true,
            "Each shuffled cycle visits every file without an immediate repeat across the boundary");
        previousBackground = next;
    }
}
var retry = new BackgroundPlaylist(new[] { "good.png", "missing.webm" }, new System.Random(5));
Expect(retry.TryNext("good.png", out string bad) && bad == "missing.webm", true, "The next file differs from the current still");
retry.Reject("missing.webm");
Expect(retry.Count == 1 && !retry.ShouldQueue(true), true, "A failed file leaves the remaining still in place");
retry.Reject("good.png");
Expect(!retry.TryNext("", out _), true, "Rejecting every file exhausts the playlist");

Expect(BackgroundPlayback.ImageFileAllowed(64L * 1024 * 1024), true, "The exact image byte limit is allowed");
Expect(BackgroundPlayback.ImageFileAllowed(64L * 1024 * 1024 + 1), false, "Files larger than 64 MB are rejected");
Expect(BackgroundPlayback.ImageFileAllowed(0), false, "Empty files are rejected");
Expect(BackgroundPlayback.ImageDimensionsAllowed(8192, 4096), true, "The exact image dimension limit is allowed");
Expect(BackgroundPlayback.ImageDimensionsAllowed(1, 8193), false, "The long side limit applies in portrait");
Expect(BackgroundPlayback.DisplaySize(8192, 4096) == (4096, 2048), true, "Large stills downscale to 4096 without stretching");
Expect(BackgroundPlayback.DisplaySize(1536, 4096) == (1536, 4096), true, "A still already within the display limit is kept");
byte[] pngHeader = { 137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 13, 73, 72, 68, 82, 0, 0, 0x20, 0, 0, 0, 0x10, 0 };
Expect(BackgroundPlayback.ImageDimensions(pngHeader) == (8192, 4096), true, "PNG dimensions are read from IHDR before decoding");
pngHeader[19]++;
var oversizePng = BackgroundPlayback.ImageDimensions(pngHeader);
Expect(BackgroundPlayback.ImageDimensionsAllowed(oversizePng.Width, oversizePng.Height), false, "An oversized PNG header is rejected");
byte[] jpegHeader = { 0xff, 0xd8, 0xff, 0xe0, 0, 4, 0, 0, 0xff, 0xc2, 0, 11, 8, 8, 0, 16, 0, 1, 1, 17, 0, 0xff, 0xd9 };
Expect(BackgroundPlayback.ImageDimensions(jpegHeader) == (4096, 2048), true, "Progressive JPEG dimensions are read from the start-of-frame marker");
Expect(BackgroundPlayback.ImageDimensions(new byte[] { 0xff, 0xd8, 0xff, 0xc0, 0, 1 }) == (0, 0), true,
    "Malformed JPEG segment lengths are rejected before decoding");

var wideBackground = BackgroundPlayback.CoverUv(2f, 1.5f);
Near(wideBackground.X, 0.125f, "Wide art crops equally from both sides");
Near(wideBackground.Width, 0.75f, "Wide art uses only the width needed to cover");
var tallBackground = BackgroundPlayback.CoverUv(1f, 2f);
Near(tallBackground.Y, 0.25f, "Tall art crops equally from top and bottom");
Near(tallBackground.Height, 0.5f, "Tall art uses only the height needed to cover");
Expect(BackgroundPlayback.CoverUv(1.5f, 1.5f) == (0f, 0f, 1f, 1f), true, "Matching aspect ratios use the entire image");
Expect(BackgroundPlayback.Fade(BackgroundTransition.Crossfade, 0.25f) == (0.25f, 0f), true, "Crossfade blends in the next item without a black overlay");
Expect(BackgroundPlayback.Fade(BackgroundTransition.FadeThroughBlack, 0.25f) == (0f, 0.5f), true, "The outgoing item fades to black in the first half");
Expect(BackgroundPlayback.Fade(BackgroundTransition.FadeThroughBlack, 0.5f) == (1f, 1f), true, "Items swap under fully opaque black");
Expect(BackgroundPlayback.Fade(BackgroundTransition.FadeThroughBlack, 0.75f) == (1f, 0.5f), true, "Black fades away over the incoming item");
Expect(BackgroundPlayback.Fade(BackgroundTransition.FadeThroughBlack, 1.2f) == (1f, 0f), true, "Late frames finish the transition fully visible");

Expect(HudAttachmentMigration.Parse("True", HudAttachment.Hidden) == HudAttachment.Aircraft, true, "Old visible HUD settings must stay aircraft-attached");
Expect(HudAttachmentMigration.Parse("False", HudAttachment.Aircraft) == HudAttachment.Hidden, true, "Old hidden HUD settings must remain hidden");
Expect(HudAttachmentMigration.Parse("Camera", HudAttachment.Aircraft) == HudAttachment.Camera, true, "Camera attachment must survive restart");
Expect(HudAttachmentMigration.Parse("hidden", HudAttachment.Aircraft) == HudAttachment.Hidden, true, "HUD mode parsing is case insensitive");
Expect(HudAttachmentMigration.Parse("99", HudAttachment.Aircraft) == HudAttachment.Aircraft, true, "Invalid numeric HUD modes must fall back safely");
Expect(HudAttachmentMigration.Parse("bad", HudAttachment.Aircraft) == HudAttachment.Aircraft, true, "Invalid HUD settings must fall back safely");
Expect(Enum.GetNames<HudAttachment>().LastOrDefault() == "Hidden", true, "Hidden must be the last dropdown option");

// HUD placement must be independent of the native HMD's screen-fixed readouts.
Expect(HudLayoutMath.IsFlightInstrument(0), true, "Real HUD instruments participate in attachment");
Expect(HudLayoutMath.IsFlightInstrument(1), false, "Helmet duplicates are excluded from aircraft frame calculations");
Expect(HudLayoutMath.IsFlightInstrument(2), false, "Cockpit MFDs are excluded from flight HUD attachment");
Vector3 top = new Vector3(0f, 100f, 0f);
Vector3 left = new Vector3(-100f, 0f, 0f);
float leftBank = HudLayoutMath.BankDegrees(Vector3.left, Vector3.up);
float rightBank = HudLayoutMath.BankDegrees(Vector3.right, Vector3.down);
Near(leftBank, 90f, "A left bank uses a positive UI bank angle");
Near(rightBank, -90f, "A right bank uses a negative UI bank angle");
Near(HudLayoutMath.PlaceOffset(top, HudAttachment.Aircraft, leftBank).x, -100f, "Aircraft compass moves left in a left knife-edge bank");
Near(HudLayoutMath.PlaceOffset(top, HudAttachment.Aircraft, rightBank).x, 100f, "Aircraft compass moves right in a right knife-edge bank");
Near(HudLayoutMath.PlaceOffset(left, HudAttachment.Aircraft, leftBank).y, -100f, "Aircraft speed cluster banks with the plane instead of counter-rotating");
foreach (float bank in new[] { -180f, -90f, -45f, 0f, 45f, 90f, 180f })
{
    Vector3 fixedOffset = HudLayoutMath.PlaceOffset(new Vector3(-120f, 30f, 0f), HudAttachment.Camera, bank);
    Near(fixedOffset.x, -120f, "Camera speed/radar layout never moves with aircraft bank");
    Near(fixedOffset.y, 30f, "Camera layout stays upright through inverted flight");
}
Near(HudLayoutMath.BankDegrees(Vector3.forward, Vector3.up), 90f, "Looking along aircraft up falls back to projected wing direction");
Near(HudLayoutMath.BankDegrees(new Vector3(-0.5f, 0.5f, 0.7f), Vector3.right), 45f, "Off-axis bank uses projected up, not Euler z subtraction");
Vector3 invertedTop = HudLayoutMath.PlaceOffset(top, HudAttachment.Aircraft, 180f);
Near(invertedTop.y, -100f, "Aircraft instruments follow an inverted aircraft");

// Picture-in-picture placement is clamped to the main camera viewport rather than
// assuming 16:9, full screen, or a particular HUD canvas scale.
var picture = TargetingScreenLayout.Calculate(1920f, 1080f, 100f, 25f, 24f, 1.8f);
Near(picture.Width, 460.8f, "Target screen width defaults to 24 percent of the viewport");
Near(picture.Height, 256f, "Target screen preserves the native feed aspect");
Near(picture.Left + picture.Width, 1908f, "Default panel sits against the right margin");
Expect(picture.Top > 150f && picture.Top < 300f, true, "Default panel leaves upper-right space for weapon selection");
foreach (var viewport in new[] { (1920f, 1080f), (1920f, 1200f), (1280f, 1024f), (3440f, 1440f), (640f, 480f) })
foreach (float x in new[] { -20f, 0f, 50f, 100f, 120f })
foreach (float y in new[] { -20f, 0f, 50f, 100f, 120f })
{
    var panel = TargetingScreenLayout.Calculate(viewport.Item1, viewport.Item2, x, y, 50f, 1.8f);
    Expect(panel.Left >= 0f && panel.Top >= 0f && panel.Left + panel.Width <= viewport.Item1 + 0.01f
        && panel.Top + panel.Height <= viewport.Item2 + 0.01f, true, "Movable target screen remains inside wide, tall and 16:10 viewports");
}
var portraitFeed = TargetingScreenLayout.Calculate(1920f, 1080f, 100f, 100f, 50f, 0.25f);
Expect(portraitFeed.Top + portraitFeed.Height <= 1080f && portraitFeed.Left + portraitFeed.Width <= 1920f, true, "An unusual tall feed is fitted without clipping");
Near(portraitFeed.Width / portraitFeed.Height, 0.25f, "Fitting an unusual feed does not stretch it");
var invalidAspect = TargetingScreenLayout.Calculate(1920f, 1080f, 0f, 0f, 24f, float.NaN);
Near(invalidAspect.Width / invalidAspect.Height, 1.8f, "An unavailable aspect uses the native default safely");
var rightBottom = TargetingScreenLayout.Calculate(1920f, 1080f, 100f, 100f, 24f, 1.8f);
Near(rightBottom.Top + rightBottom.Height, 1068f, "The bottom position slider respects the lower margin");
TargetingScreenLayout.PositionPercent(1920f, 1080f, 24f, 1.8f, picture.Left, picture.Top,
    out float draggedX, out float draggedY);
Near(draggedX, 100f, "Dragging back to the original screen position preserves horizontal alignment");
Near(draggedY, 25f, "Dragging back to the original screen position preserves vertical alignment");
TargetingScreenLayout.PositionPercent(1920f, 1080f, 40f, 1.8f, 400f, 200f, out draggedX, out draggedY);
var resizedPicture = TargetingScreenLayout.Calculate(1920f, 1080f, draggedX, draggedY, 40f, 1.8f);
Near(resizedPicture.Left, 400f, "Resizing an interior panel anchors its left edge");
Near(resizedPicture.Top, 200f, "Resizing an interior panel anchors its top edge");
TargetingScreenLayout.PositionPercent(1920f, 1080f, 40f, 1.8f, -100f, 2000f, out draggedX, out draggedY);
Near(draggedX, 0f, "Dragging off the left edge clamps the panel");
Near(draggedY, 100f, "Dragging off the bottom edge clamps the panel");
for (int bit = 0; bit < 9; bit++)
{
    // Disable each required condition in isolation, or enable landing mode.
    bool[] flags = { true, true, true, true, true, true, true, false, true };
    flags[bit] = !flags[bit];
    var unavailable = new TargetingScreenState(flags[0], flags[1], flags[2], flags[3], flags[4], flags[5], flags[6], flags[7], flags[8]);
    Expect(unavailable.Visible, false, "No stale feed is shown when an availability condition fails");
}
Expect(new TargetingScreenState(true, true, true, true, true, true, true, false, true).Visible, true,
    "A running native targeting feed appears on the local chase HUD");
Expect(TargetingScreenLayout.FrameAspect(1.8f) == 1.8f && TargetingScreenLayout.FrameAspect(5.5f) == 5.5f &&
    TargetingScreenLayout.FrameAspect(float.NaN) == TargetingScreenLayout.DefaultAspect && TargetingScreenLayout.FrameAspect(0.1f) == 0.8f,
    true, "The targeting frame follows a wide feed");
TargetingScreenLayout.FitHeight(100f, 1.8f, 2.4f, out float normalWidth, out float normalHeight);
TargetingScreenLayout.FitHeight(100f, 6f, 2.4f, out float wideWidth, out float wideHeight);
Expect(Math.Abs(normalWidth - 180f) < 0.01f && Math.Abs(normalHeight - 100f) < 0.01f && Math.Abs(wideWidth - 240f) < 0.01f &&
    Math.Abs(wideHeight - 40f) < 0.01f, true, "A strip section keeps its height until the feed is very wide, then gets shorter");
var fittedImage = TargetingScreenLayout.FitImage(460.8f, 256f, 2f, 1.8f);
Near(fittedImage.Width / fittedImage.Height, 1.8f, "The border does not distort the actual video image");
Expect(fittedImage.Left >= 2f && fittedImage.Top >= 2f, true, "The image stays inside its frame padding");
var squareFrame = TargetingScreenLayout.FitImage(300f, 300f, 2f, 1.8f);
Near(squareFrame.Width / squareFrame.Height, 1.8f, "A square frame still displays an unstretched wide sensor image");
Expect(squareFrame.Top > 2f && squareFrame.Left >= 2f, true, "Unusual aspect ratios are centered inside the frame");

var feedReadiness = new TargetingFeedReadiness();
Expect(feedReadiness.CanShow(10), false, "An unobserved feed cannot be displayed");
feedReadiness.Observe(1, 2, 10);
Expect(feedReadiness.CanShow(10), false, "A created texture is not proof of a rendered sensor frame");
feedReadiness.Rendered(99, 2, 10);
Expect(feedReadiness.CanShow(11), false, "An unrelated camera cannot validate the texture");
feedReadiness.Rendered(1, 99, 10);
Expect(feedReadiness.CanShow(11), false, "Rendering a different texture cannot validate this feed");
feedReadiness.Rendered(1, 2, 10);
Expect(feedReadiness.CanShow(10), true, "A completed sensor render may be displayed later in the same frame");
feedReadiness.Observe(1, 2, 11);
Expect(feedReadiness.CanShow(11), true, "The first complete native sensor frame can be displayed");
Expect(feedReadiness.CanShow(12), true, "An active sensor does not blink when its render rate differs from the game frame rate");
feedReadiness.Rendered(1, 2, 12);
Expect(feedReadiness.CanShow(13), true, "A resumed native camera supplies a fresh frame");
feedReadiness.Observe(3, 2, 13);
Expect(feedReadiness.CanShow(13), false, "Aircraft/camera replacement invalidates a reused texture");
feedReadiness.Rendered(1, 2, 13);
Expect(feedReadiness.CanShow(14), false, "The previous aircraft cannot validate a new camera");
feedReadiness.Rendered(3, 2, 13);
Expect(feedReadiness.CanShow(14), true, "A new camera becomes ready after its own render");
feedReadiness.Observe(3, 4, 14);
Expect(feedReadiness.CanShow(14), false, "A resized/replaced texture waits for new content");
feedReadiness.Rendered(3, 4, 14);
Expect(feedReadiness.CanShow(15), true, "The replacement texture becomes ready after rendering");
feedReadiness.Reset();
Expect(feedReadiness.CanShow(15), false, "Leaving chase or clearing a target resets feed readiness");
feedReadiness.Observe(3, 4, 15);
Expect(feedReadiness.CanShow(16), false, "Reactivating cannot display the previous session's texture");
feedReadiness.Rendered(3, 4, 14);
Expect(feedReadiness.CanShow(16), false, "A render from before activation is rejected");
feedReadiness.Rendered(3, 4, 16);
Expect(feedReadiness.CanShow(16), true, "OnGUI can use this frame after the native render callback");
Expect(feedReadiness.CanShow(19), true, "Several non-rendering game frames do not hide a still-active native sensor");
Expect(feedReadiness.CanShow(15), false, "A future render cannot validate an earlier frame");
feedReadiness.Reset();
Expect(feedReadiness.CanShow(19), false, "Stopping a camera or losing context invalidates its last image immediately");

HudLayoutStamp LayoutStamp(int canvas = 1, float width = 1920f, float height = 1080f, float scale = 1f,
    HudAttachment left = HudAttachment.Camera, HudAttachment right = HudAttachment.Camera,
    HudAttachment compass = HudAttachment.Camera, HudAttachment waterline = HudAttachment.Aircraft) =>
    new(canvas, new Vector2(width, height), new Vector3(scale, scale, scale), left, right, compass, waterline);
HudLayoutStamp stableLayout = LayoutStamp();
Expect(stableLayout.Matches(LayoutStamp()), true, "Ordinary flight/camera frames retain the existing HUD attachments");
Expect(stableLayout.Matches(LayoutStamp(width: 1920.001f, scale: 1.00001f)), true, "Subpixel layout noise does not trigger reparenting");
Expect(stableLayout.Matches(LayoutStamp(canvas: 2)), false, "A new HUD canvas recaptures original layout");
Expect(stableLayout.Matches(LayoutStamp(width: 1600f)), false, "A changed resolution width rebuilds layout");
Expect(stableLayout.Matches(LayoutStamp(height: 1200f)), false, "A changed resolution height rebuilds layout");
Expect(stableLayout.Matches(LayoutStamp(scale: 1.2f)), false, "A changed HUD scale rebuilds layout");
Expect(stableLayout.Matches(LayoutStamp(left: HudAttachment.Aircraft)), false, "Changing left attachment restores its native layout");
Expect(stableLayout.Matches(LayoutStamp(right: HudAttachment.Hidden)), false, "Hiding the right group rebuilds visibility immediately");
Expect(stableLayout.Matches(LayoutStamp(compass: HudAttachment.Aircraft)), false, "Changing compass attachment rebuilds layout");
Expect(stableLayout.Matches(LayoutStamp(waterline: HudAttachment.Hidden)), false, "Changing waterline attachment rebuilds layout");

// Screen-space layout must survive a world-origin translation followed by Unity
// restoring the Canvas root. Exercise the production mapper with real Unity maths.
foreach (var size in new[] { new Vector2(1920f, 1200f), new Vector2(1920f, 1080f), new Vector2(1280f, 1024f) })
foreach (float uiScale in new[] { 0.5f, 1f, 1.5f, 2f })
foreach (float pivot in new[] { 0f, 0.5f, 1f })
{
    Rect pixels = new Rect(0f, 0f, size.x, size.y);
    Rect localRect = new Rect(-size.x * pivot / uiScale, -size.y * pivot / uiScale, size.x / uiScale, size.y / uiScale);
    Vector3 canvasRoot = new Vector3(size.x * pivot, size.y * pivot, 0f);
    foreach (var screenPoint in new[] { size * 0.5f, Vector2.zero, size, new Vector2(size.x * 0.2f, size.y * 0.65f) })
    {
        Expect(HudCanvasMath.TryScreenToLocal(screenPoint, pixels, localRect, out Vector3 localPoint), true,
            "Every tested screen size, HUD scale and canvas pivot maps into local UI coordinates");
        Vector3 expectedScreen = new Vector3(screenPoint.x, screenPoint.y, 0f);
        Expect((canvasRoot + localPoint * uiScale - expectedScreen).sqrMagnitude < 0.001f, true,
            "Canvas-local placement preserves the requested pixel position");
        foreach (Vector3 originShift in new[] { new Vector3(1024f, 0f, 0f), new Vector3(-2048f, 1024f, 0f), new Vector3(0f, -1024f, 0f) })
        {
            // The old world-position assignment compensates for the temporary
            // root translation. After root reset that becomes an unwanted jump.
            Vector3 shiftedRoot = canvasRoot - originShift;
            Vector3 oldLocal = (expectedScreen - shiftedRoot) / uiScale;
            Vector3 oldRendered = canvasRoot + oldLocal * uiScale;
            Expect((oldRendered - expectedScreen).sqrMagnitude > 100000f, true,
                "World placement has a demonstrable one-frame jump if the canvas root is reset after an origin shift");
            Expect((canvasRoot + localPoint * uiScale - expectedScreen).sqrMagnitude < 0.001f, true,
                "Canvas-local presentation remains correct after root reset without adding an origin compensation");
        }
    }
}
Expect(HudCanvasMath.TryScreenToLocal(new Vector2(700f, 500f), new Rect(0f, 0f, 1920f, 1200f),
    new Rect(-960f, -600f, 1920f, 1200f), out Vector3 subViewPoint), true,
    "A camera viewport center can be mapped into a larger HUD canvas");
Near(subViewPoint.x, -260f, "Sub-viewport positioning retains the requested horizontal screen coordinate");
Near(subViewPoint.y, -100f, "Sub-viewport positioning retains the requested vertical screen coordinate");
Expect(HudCanvasMath.TryScreenToLocal(new Vector2(1100f, 700f), new Rect(100f, 100f, 2000f, 1200f),
    new Rect(-500f, -300f, 1000f, 600f), out Vector3 shiftedPixelPoint), true,
    "Canvas pixel rectangles with a nonzero display origin are supported");
Near(shiftedPixelPoint.sqrMagnitude, 0f, "The center of a nonzero pixel rectangle maps to the local center");
Expect(HudCanvasMath.TryScreenToLocal(Vector2.zero, new Rect(0f, 0f, 0f, 1200f), new Rect(-960f, -600f, 1920f, 1200f), out _), false,
    "A minimized/zero-width viewport cannot generate invalid placement");
Expect(HudCanvasMath.TryScreenToLocal(new Vector2(float.NaN, 0f), new Rect(0f, 0f, 1920f, 1200f), new Rect(-960f, -600f, 1920f, 1200f), out _), false,
    "Invalid aircraft projection cannot poison the canvas position");
Expect(HudCanvasMath.TryScreenToLocal(new Vector2(float.PositiveInfinity, 0f), new Rect(0f, 0f, 1920f, 1200f), new Rect(-960f, -600f, 1920f, 1200f), out _), false,
    "Infinite near-plane projection is rejected");
Vector3 scaledNeutral = HudCanvasMath.RelativeOffset(new Vector3(-150f, 25f, 4f), new Vector3(2f, 3f, 1f), new Vector3(4f, 6f, 2f));
Near(scaledNeutral.x, -75f, "Neutral instrument offset uses scale relative to the canvas");
Near(scaledNeutral.y, 12.5f, "Nonuniform reference/canvas scale is preserved");
Near(scaledNeutral.z, 2f, "Neutral depth is expressed in canvas units too");
Expect(HudCanvasMath.HasPositionDrift(scaledNeutral, scaledNeutral), false, "A stable local pose does not produce a drift report");
Expect(HudCanvasMath.HasPositionDrift(scaledNeutral, scaledNeutral + new Vector3(0.005f, 0f, 0f)), false,
    "Sub-pixel numerical noise is below the presentation drift threshold");
Expect(HudCanvasMath.HasPositionDrift(scaledNeutral, scaledNeutral + Vector3.right), true,
    "A late layout shift of a widget is detected before rendering");
Expect(HudCanvasMath.HasPositionDrift(scaledNeutral, new Vector3(float.NaN, 0f, 0f)), true,
    "A nonfinite late-written widget position is detected for correction");

// Copilot voices: what a sound file is for, the subtitle lines, and the .7z reader.
foreach (var (file, wanted) in new[] { ("bomb_1", VoiceEvent.fireBomb), ("fox2_12", VoiceEvent.fireFox2), ("RwrOnFox3 (2)", VoiceEvent.RwrOnFox3),
    ("rwr_on_fox2_1", VoiceEvent.RwrOnFox2), ("beingJammed  (2)", VoiceEvent.beingJammed), ("fuelLow ", VoiceEvent.fuelLow), ("Eject (1)", VoiceEvent.Eject) })
    Expect(VoiceEvents.OfFile(file).SetEquals(new[] { wanted }), true, $"Voice file {file}");
Expect(VoiceEvents.OfFile("hit kill_3").SetEquals(new[] { VoiceEvent.HitMarker, VoiceEvent.killGeneric }), true, "Voice file for two events");
Expect(VoiceEvents.OfFile("random name").Count == 0, true, "Unknown voice file");
foreach (VoiceEvent e in System.Enum.GetValues<VoiceEvent>())
    Expect(VoiceEvents.DefaultPriorities().ContainsKey(e), true, $"{e} has a priority");
Expect(VoiceLine.TryParse("fox2_1.wav, Galaxy: Fox Two, good separation. [01:03]", out string voiceFile, out VoiceLine voiceLine)
    && voiceFile == "fox2_1.wav" && voiceLine.Speaker == "Galaxy" && voiceLine.Text == "Fox Two, good separation." && voiceLine.Seconds == 63f, true, "Voice subtitle line");
Expect(VoiceLine.TryParse("# a comment", out _, out _), false, "Not a voice subtitle line");
Expect(VoiceLine.TryParse("jump_1.wav, Prez: [SFX: woodblock] [00:04]", out _, out _), false, "Noises get no subtitle");
Expect(VoiceLine.TryParse("damage_1.wav, Prez: [coughing] Still here! [laughs] [00:04]", out _, out VoiceLine coughing)
    && coughing.Text == "[coughing] Still here! [laughs]", true, "Speech with a noise in it keeps its subtitle");
string[] voiceTexts = { "galaxy", "eyetee", "highfleet2", "highfleetru", "jester", "klawshout", "pixy", "prez", "prez_monarch", "skyeye" };
foreach (var (folder, text) in new[] { ("Galaxy2 (by Nikkorap)", "galaxy"), ("Galaxy", "galaxy"), ("AWACS Sky Eye (by Littlesneez)", "skyeye"),
    ("Eye-Tee_Driver", "eyetee"), ("Prez _Monarch", "prez_monarch"), ("Prez (by Nikkorap)", "prez"), ("KlawShout (Klawifiantix) MP3", "klawshout"),
    ("Highfleet2 (by phoenix1509)", "highfleet2"), ("HighfleetRu (by giorno0075)", "highfleetru"), ("Pixy (by Littlesneez)", "pixy"), ("WSO Jester (by lazy1lol)", "jester"), ("Jester", "jester"), ("Unknown pack", null) })
    Expect(VoicePacks.BestMatch(folder, voiceTexts) == text, true, $"Subtitles for {folder}");
var unpacked = SevenZip.Read(System.Convert.FromBase64String("N3q8ryccAAOehrTUswYAAAAAAAAjAAAAAAAAAOLBM0kAIhlIJ3evCK1xEeMt+0d8k3PGrqV4JH+OszvM6nwUmwOJ/GgvD0dWN5TTgyygqxizvEGQo7dFnjnKiz95a7GKSUULZwOmGqRJzjm6PhqM7TB/UrT2xsL3EVxAyNghK/a6puZ4GhOCN2INiUPBNVzpznL71ypjWZkcKg+PKlXJ9d/MUeJk9n9n0TqDb47P5/AuHn3BaOsNeoHltNk1NZiK4qZvts/FsYQlskCfHkV4fSgFdOywGaeorQE2df1sznJH7IxztBPLcYH+Qt9S+BWKQSz1RJM5Oo2hS+iOWyB1VuOmDHfyk0BCPdqFVQxNlDxv4VGdo5JtUfQ0Z2bj395BauBFsH4fDz7CGVQIT1xTOwHALy0LvECkKPqM8h4gO1kcvRuRnXHg42SkfZgTejFSyD/2HicmCptvee5X0o5OOIFr7Ppei2i1uQbpKhCwDvGGZXxpO0bR96UU/ABoyD2IuVcGWsPoBmOV68So3s9+jPYbe3dOoFnfB6di8+W7AAruZgrhAOMq0YZfl/8uF/BM67+iSgKsTIQ2ppY9RZn57sviFPdQI1/DiH+sVrEuZswrd6dXQXCE7RKF1y9QUZvlHYv/QalC6hDlwYiMsFXb3aQn8C2SDQsKSAGdeZ4xqA1XxwWmvQjUD9+z6lrMxVvELavcGOCsU2GGPB8Q1dg3tHlU+XIi37n+qJnZrltBT/H9miNcncKXVIPNrLaeVW9lBSu2GfU7NPMzvpnRvteci654ZdzVzli88CBbyeO5rLF3M7eBU9bJZJY8SsvW6kfvKNM84E0wxhi4/EKAo2Qs7qYfzn0IP4jc4ss3E2fg204CITNKR9sugA4EwoXvaDQRE+d1j5DD9XpLo8A7ClJCDfZgr5EtvbRT9eE0W6RwNKm9pCexZPGTCDWvJUrXLlrHjU/lr2K2PzHBbxqT3AEfDcTvrjG4dUnJS1KdjsdMzLyV/FCapLUr6oZPO+57/9MIv82eOAc9soW5ve/ir+BnMXDnUjzSZiC9UeZo/Y6tml7dujQyZcBgN00Xs/UpubFsgvR0bdR7iotj+ZW5zkIaDWbldDSBkmue84VeqJw0JKErwEbJrQXHdcWAZ8YyRXF27imdFyxEyWUB9CsTtdVaxnlm/i0ymNJya6e9tV3XX8vQZ4oVkDe/zWN1/ztZypcVy5/N/wzSc/BnpfFnOnSf1vyCsIRqOcmKotsQXkLd6Tm9HGQQxyvJHnNsBNadh4E6wgKgWyGxiEk4ULkF2y+Tx6LgCjyDEOpQepffKPVkE6y0GzOlURM06xJy0Vy78VbDEVNQVJn+nAOR1jYmpiobJOy2TAccHneMd3kKKdd+zeW/HgW2I2M6npb3UBND1U8zDWeAzaYEOgjSz29fA9c4H7pI91aFkZjULN/YQ1XxqoE61HbVwkt7j91E44OmC9UWo4zUhINuoEeeARmaawNs608tHeISYC5vtstGgAhgFSeL59zq7mScSspyLaVkrmYUAKm7vwL5i4HtUZPpi2UnAh+IuUpbxcqrkO1MD/KWYsobvIh7JPYKUeAk7yE40H0gMk7a2Y3wH4LAOh2RTdGuSdQOAEhoEoYOUKYEUHvYttaaLVrnqG7xScRkPhFx9ID1hzfR07YPXXOWXkp8yumQzhcopL/w25D2roda5Q/kl93dMfak7M05P22Q0ttImL/9PjefqRexAUx9JOyo4jUQQPSOEsDn4juhizvH7/e0MLJxwotxhdEmBrHLRqPwwBDXfinWK68+Q8esaD4lioziBPTp+1EiBav+pV033aolpGmVwFVtPUA4pvNSUWuizJx9Q8zKhHEhdwC3jh01YEUzBP2kNIQqESutxQ94pH1a+KXN26APwolW1TsUCnPO22Imm2N9VW0t0CaFXEuWp5jAKI1/sDBi44HL60icMArM3zgZ+ckfX+GBiapWE3slxdi0y5rC/gQu6cqmn8yjcOjSKGm4OomkD6EKXZXzBhKmYjqbeD4wr3ivG6BeQtyGaz0oFzwNcI2f7ZfaijDASusCkszq+UyAGEHcB4YOscgwdlgXrvdFmXTVB+P//7sFUAAAAIEzB64P1W8paPnGZtqOHGFTG/1yJ1K1bbGiZMWVlsa3Khczdc5Su2GMczrgIHpBeSizQHCzqIf35Nhatbb7RDxeH9/GQmG5OJURrolGQtMtJt++B2IYtGG53qnPg5oyZa2Bn9jcgx4Hmdhgc/ICdN2RM3M/B/42sTcBFq8wz9DuR2wSwQHShBTZAqmsfDimRAC28T9y4xe2JPQLe/f//vOkABcGhg8BCYCkAAcLAQABIwMBAQVdAACAAAyA9woB63YAqwAA"));
Expect(unpacked.Count == 2 && unpacked[0].Path == "pack/eventPriorities.txt" && System.Text.Encoding.ASCII.GetString(unpacked[0].Data).StartsWith("Death=100")
    && unpacked[1].Path == "pack/fox2_1.wav" && unpacked[1].Data.Length == 1844, true, ".7z archive");
Color32 pale = new(128, 255, 131, 255), faded = OutlineFade.FromAdditive(new Color32(32, 64, 33, 255)), gone = OutlineFade.FromAdditive(new Color32(0, 0, 0, 255));
Expect(gone.a == 0, true, "A part faded to black is invisible with the outline");
Expect(OutlineFade.OutlineAlpha(gone.a, 0.8f) == 0, true, "... and so is its outline");
Expect(OutlineFade.FromAdditive(pale).Equals(pale), true, "Full brightness colours stay as they are");
Expect(faded.g == 255 && faded.a is > 100 and < 140, true, "A half faded part keeps its colour and turns transparent");
Expect(OutlineFade.OutlineAlpha(255, 0.8f) == 204 && OutlineFade.OutlineAlpha(128, 0.8f) == 102, true, "The outline fades with its part");
bool refused = false;
try { SevenZip.Read(new byte[64]); } catch (InvalidDataException) { refused = true; }
Expect(refused, true, "Not a .7z archive");

if (failures > 0)
{
    Console.Error.WriteLine($"{failures} of {checks} checks failed.");
    return 1;
}
Console.WriteLine($"PASS: {checks} HUD layout, attachment, canvas, targeting-screen, capacitor and title-menu checks.");
return 0;
