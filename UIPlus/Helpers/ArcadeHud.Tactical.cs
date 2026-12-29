using System.Collections.Generic;
using NuclearOption.UIStyleSystem;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UIPlus.Helpers;

internal static partial class ArcadeHud
{
    private static bool _tactical;
    private static readonly Color TacticalAccent = new Color32(255, 200, 61, 255);
    private static readonly Color TacticalPanel = new(0.025f, 0.045f, 0.07f, 0.70f);
    private static readonly Color TacticalRule = new(0.88f, 0.93f, 0.98f, 0.55f);
    private static readonly Color TacticalFriendly = new Color32(72, 177, 255, 255);
    private static readonly Color TacticalDanger = new Color32(255, 91, 78, 255);
    private static readonly Vector2 TacticalTopLeft = new(0f, 1f);
    private static readonly Vector2 TacticalTop = new(0.5f, 1f);
    private const float TacticalRow = 20f;
    // The PROP row lifts everything above it by one row.
    private static float TacticalLift => _hasPusher ? TacticalRow : 0f;
    private static Vector2 TacticalStatusBase => new(0f, 55f + TacticalLift);
    private static readonly Vector2 TacticalTrayBase = new(484f, 95f);
    private static readonly Vector2 TacticalTuckBase = new(307f, 72f);
    private const float TacticalTuckScale = 0.72f;
    private static readonly List<(RectTransform Mark, TextMeshProUGUI Label)> TacticalTicks = new();
    private static readonly List<Image> TacticalHealth = new();
    private static readonly List<UnitPart> TacticalParts = new();
    private static RectTransform _tacticalCompass, _tacticalMapFrame;
    private static TextMeshProUGUI _tacticalHeading, _tacticalPlace, _tacticalName, _tacticalTarget;
    private static Airbase[] _tacticalAirbases;
    private static float _tacticalNext;
    private static int _tacticalFirstTick;

    private static void CaptureTacticalGaugeColours(Borrowed gauge)
    {
        Transform needle;
        Transform input;
        TextMeshProUGUI label;
        if (gauge.Node.TryGetComponent(out NozzleGauge nozzle))
        {
            needle = TrayPivot(nozzle, NozzleIcon, "nozzleIcon", "nozzlePivot/nozzleIcon");
            input = TrayPivot(nozzle, NozzleInput, "inputPivot", "inputPivot");
            label = Get<TextMeshProUGUI>(nozzle, "label");
        }
        else if (gauge.Node.TryGetComponent(out WingAngleGauge wing))
        {
            needle = TrayPivot(wing, WingIcon, "wingIcon", "wingPivot/wingIcon");
            input = TrayPivot(wing, WingInput, "inputPivot", "inputPivot");
            label = Get<TextMeshProUGUI>(wing, "label");
        }
        else return;

        gauge.Colours = new();
        foreach (Graphic graphic in gauge.Node.GetComponentsInChildren<Graphic>(true))
        {
            bool accent = graphic == label || (needle != null && graphic.transform.IsChildOf(needle))
                || (input != null && graphic.transform.IsChildOf(input));
            gauge.Colours.Add((graphic, graphic.color, accent ? TacticalAccent : Color.white));
        }
    }

    private static void UpdateTacticalGaugeColours()
    {
        foreach (Borrowed gauge in BorrowedGauges)
        {
            if (gauge.Colours == null) continue;
            for (int i = 0; i < gauge.Colours.Count; i++)
            {
                var (graphic, _, tactical) = gauge.Colours[i];
                if (graphic == null) continue;
                Color current = graphic.color;
                Color tinted = ColourWithAlpha(tactical, current.a);
                if (current == tinted) continue;
                // Stock refresh drives alpha and a theme change can supply a new stock RGB.
                gauge.Colours[i] = (graphic, current, tactical);
                graphic.color = tinted;
            }
        }
    }

    private static void RestoreTacticalGaugeColours(Borrowed gauge)
    {
        if (gauge.Colours == null) return;
        foreach (var (graphic, stock, tactical) in gauge.Colours)
        {
            if (graphic == null) continue;
            Color current = graphic.color;
            if (current == ColourWithAlpha(tactical, current.a))
                graphic.color = ColourWithAlpha(stock, current.a);
        }
    }

    private static Color ColourWithAlpha(Color colour, float alpha) => new(colour.r, colour.g, colour.b, alpha);

    private static RectTransform TacticalRect(string name, Transform parent, float x, float y, float width, float height) =>
        Rect(name, parent, TacticalTopLeft, TacticalTopLeft, new Vector2(x, y), new Vector2(width, height));

    private static TextMeshProUGUI TacticalLabel(string name, Transform parent, float size, float x, float y, float width, float height,
        string value = "", TextAlignmentOptions alignment = TextAlignmentOptions.Left)
    {
        var label = Text(name, parent, size, alignment);
        Pin(label.rectTransform, TacticalTopLeft, new Vector2(width, height), new Vector2(x, y));
        label.text = value;
        label.color = Color.white;
        if (_minimal && _builtContrast != TextHalo.Strength.Off) TextHalo.Add(label, _builtContrast);
        label.fontStyle = FontStyles.UpperCase;
        label.overflowMode = TextOverflowModes.Ellipsis;
        return label;
    }

    private static string TacticalKey(string action)
    {
        var input = GameManager.playerInput;
        if (input == null) return "";
        int id = Rewired.ReInput.mapping.GetActionId(action);
        if (id < 0) return "";
        var binding = input.controllers.maps.GetFirstElementMapWithAction(input.controllers.GetLastActiveController()?.type ?? Rewired.ControllerType.Keyboard, id, false)
            ?? input.controllers.maps.GetFirstElementMapWithAction(Rewired.ControllerType.Keyboard, id, false)
            ?? input.controllers.maps.GetFirstElementMapWithAction(Rewired.ControllerType.Mouse, id, false);
        return binding?.elementIdentifierName.ToUpperInvariant() ?? "";
    }

    private static void BuildTacticalLayout()
    {
        _tacticalNext = 0f;
        _tacticalAirbases = Object.FindObjectsByType<Airbase>(FindObjectsSortMode.None);
        BuildTacticalAircraft();
        BuildTacticalWeapons();
        BuildTacticalObjectives();
        BuildTacticalCompass();
        BuildTacticalTarget();
    }

    private static void BuildTacticalTarget()
    {
        var target = Rect("SelectedTarget", _root.transform, new Vector2(0.5f, 0.4f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(460f, 29f));
        _tacticalTarget = TacticalLabel("Target", target, 14f, 10f, 0f, 440f, 29f, alignment: TextAlignmentOptions.Center);
        _tacticalTarget.richText = false;
        target.gameObject.SetActive(false);
    }

    private static void BuildTacticalAircraft()
    {
        TacticalParts.Clear();
        TacticalParts.AddRange(_aircraft.GetAllParts());
        TacticalHealth.Clear();
        _speed = Rect("Aircraft", _root.transform, Vector2.zero, Vector2.zero, SpeedBase, new Vector2(478f, 198f + TacticalLift));
        _tacticalName = TacticalLabel("AircraftName", _speed, 17f, 0f, 0f, 450f, 24f);
        _tacticalName.richText = false;
        for (int i = 0; i < 12; i++)
        {
            var segment = TacticalRect("IntegritySegment", _speed, i * 25f, -29f, 22f, 6f);
            Fill(segment, TacticalFriendly);
            TacticalHealth.Add(segment.GetComponent<Image>());
        }

        TacticalLabel("SpeedLabel", _speed, 11f, 0f, -42f, 160f, 15f, "AIRSPEED");
        _speedValue = TacticalLabel("Speed", _speed, 37f, 0f, -57f, 170f, 39f);
        _alt = TacticalRect("Altitude", _speed, 172f, 0f, 176f, 116f);
        TacticalLabel("AltitudeLabel", _alt, 11f, 0f, -42f, 176f, 15f, "ALTITUDE MSL");
        _altValue = TacticalLabel("Altitude", _alt, 37f, 0f, -57f, 176f, 39f);
        _speedExtra = TacticalLabel("Flight", _speed, 12f, 0f, -99f, 348f, 16f);
        _altExtra = TacticalLabel("RadarClimb", _speed, 12f, 0f, -110f, 348f, 16f);
        _fuel = TacticalGauge("FUEL", 21f + TacticalLift);
        _throttle = TacticalGauge("THR", 1f + TacticalLift);
        if (_hasPusher) BuildPusherTactical(1f);
    }

    private static Gauge TacticalGauge(string label, float y)
    {
        var gauge = HBar(_speed, label, y);
        gauge.Length = 180f;
        gauge.Thickness = 3f;
        gauge.LevelStart = 56f;
        var row = gauge.Fill.parent;
        ((RectTransform)row.Find("Track")).sizeDelta = new Vector2(gauge.Length, 4f);
        var end = (RectTransform)row.Find("End");
        end.anchoredPosition = new Vector2(56f + gauge.Length, 0f);
        end.sizeDelta = new Vector2(1f, 8f);
        gauge.Level.sizeDelta = end.sizeDelta;
        gauge.Percent.rectTransform.anchoredPosition = new Vector2(245f, 0f);
        gauge.Percent.rectTransform.sizeDelta = new Vector2(110f, 20f);
        return gauge;
    }

    private static void BuildTacticalCompass()
    {
        _tacticalCompass = Rect("HeadingTape", _root.transform, TacticalTop, TacticalTop,
            new Vector2(0f, -22f), new Vector2(TacticalLayout.TapeWidth, 80f));
        var tape = TacticalRect("Ticks", _tacticalCompass, 0f, 0f, TacticalLayout.TapeWidth, 28f);
        tape.gameObject.AddComponent<RectMask2D>();
        Fill(TacticalRect("Baseline", tape, 0f, -25f, TacticalLayout.TapeWidth, 1f), TacticalRule);
        HudBootPart.Mark(_tacticalCompass, HudBootStage.Tape);
        TacticalTicks.Clear();
        _tacticalFirstTick = int.MinValue;
        for (int i = 0; i < TacticalLayout.TickCount; i++)
        {
            var tick = Rect("Tick", tape, TacticalTopLeft, new Vector2(0.5f, 0f), new Vector2(0f, -25f), new Vector2(1f, 5f));
            Fill(tick, TacticalRule);
            var label = TacticalLabel("Bearing", tick, 12f, -20f, 14f, 42f, 14f, alignment: TextAlignmentOptions.Center);
            TacticalTicks.Add((tick, label));
        }

        const float centre = TacticalLayout.TapeWidth / 2f;
        var index = TacticalRect("HeadingIndex", _tacticalCompass, centre - 34f, -25f, 68f, 32f);
        Fill(TacticalRect("Notch", index, 33f, 0f, 2f, 8f), TacticalAccent);
        _tacticalHeading = TacticalLabel("Heading", index, 26f, 0f, -8f, 68f, 28f, alignment: TextAlignmentOptions.Center);
        _tacticalHeading.color = TacticalAccent;
        HudBootPart.Mark(index, HudBootStage.Index);
        _tacticalPlace = TacticalLabel("Destination", _tacticalCompass, 13f, 8f, -57f,
            TacticalLayout.TapeWidth - 16f, 20f, alignment: TextAlignmentOptions.Center);
        _tacticalPlace.richText = false;
    }

    private static void FinishTactical()
    {
        _damage.SetParent(_speed, false);
        _damage.anchorMin = _damage.anchorMax = Vector2.zero;
        _damage.pivot = new Vector2(0.5f, 0.5f);
        _damage.anchoredPosition = new Vector2(414f, 95f);
        _damage.sizeDelta = new Vector2(124f, 132f);
        _damageIcons = false;
        _iconLeft.gameObject.SetActive(false);
        _iconRight.gameObject.SetActive(false);
        BuildTacticalMapFrame();
        BuildTacticalEvents();
    }

    private static void BuildTacticalMapFrame()
    {
        _tacticalMapFrame = Rect("MapFrame", _root.transform, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
        Frame(_tacticalMapFrame, TacticalRule, 1f);
        Corners(_tacticalMapFrame, 14f, TacticalAccent);
    }

    private static void RefreshTactical(Aircraft aircraft, List<WeaponStation> stations, WeaponStation current)
    {
        _speedExtra.text = _speedExtra.text.Replace("\n", "   ");
        _altExtra.text = _altExtra.text.Replace("\n", "   ");
        _tacticalName.text = aircraft.unitName;
        float integrity = 0f;
        foreach (var part in TacticalParts)
            if (part != null && part.parentUnit == aircraft) integrity += Mathf.Clamp01(part.hitPoints / 100f);
        float segments = TacticalParts.Count == 0 ? 0f : integrity * TacticalHealth.Count / TacticalParts.Count;
        Color friendly = ThemeManager.Active != null ? ThemeManager.Active.ColorTheme.HudUnitFriendly : TacticalFriendly;
        for (int i = 0; i < TacticalHealth.Count; i++)
            TacticalHealth[i].color = segments > i ? friendly : new Color(0.66f, 0.18f, 0.15f, 0.65f);
        RefreshTacticalWeapons(aircraft, stations, current);
        bool refreshMission = Time.unscaledTime >= _tacticalNext;
        RefreshTacticalTarget(aircraft, refreshMission);
        if (!refreshMission) return;
        _tacticalNext = Time.unscaledTime + 0.5f;
        RefreshTacticalObjectives(aircraft);
        RefreshTacticalBindings();
    }

    private static void UpdateTacticalFast(Aircraft aircraft)
    {
        float heading = aircraft.transform.eulerAngles.y;
        _tacticalHeading.text = TacticalLayout.Heading(heading).ToString("000");
        int first = TacticalLayout.FirstTick(heading);
        for (int i = 0; i < TacticalTicks.Count; i++)
        {
            var (mark, label) = TacticalTicks[i];
            int degree = first + i * TacticalLayout.TickStep;
            if (first != _tacticalFirstTick)
            {
                label.text = TacticalLayout.TickLabel(degree);
                mark.sizeDelta = new Vector2(1f, label.text.Length == 0 ? 5f : 10f);
            }
            float x = TacticalLayout.TickX(degree, heading);
            mark.anchoredPosition = new Vector2(x, -25f);
            mark.gameObject.SetActive(x >= 0.5f && x <= TacticalLayout.TapeWidth - 0.5f);
            label.gameObject.SetActive(label.text.Length > 0 && x >= 22f && x <= TacticalLayout.TapeWidth - 22f);
        }
        _tacticalFirstTick = first;
    }

    private static void RefreshTacticalTarget(Aircraft aircraft, bool refreshDestination)
    {
        var hud = SceneSingleton<CombatHUD>.i;
        Unit target = hud != null && hud.TargetList.Count > 0 ? hud.TargetList[0] : null;
        if (_tacticalTarget != null)
            _tacticalTarget.transform.parent.gameObject.SetActive(target != null || (!_tactical && HudLayoutEditor.IsOpen));
        string destination = "";
        if (target != null)
        {
            // Datalink data only: a lost contact shows its last known range and no closing speed.
            string range = KnownTarget.TryDistance(aircraft, target, out float metres) ? UnitConverter.DistanceReading(metres) : "---";
            string closingSpeed = KnownTarget.TryClosing(aircraft, target, out float closing)
                ? (closing < 0f ? "-" : "+") + UnitConverter.SpeedReading(Mathf.Abs(closing)) : "---";
            string name = string.IsNullOrEmpty(target.unitName) ? target.definition?.unitName : target.unitName;
            if (_tacticalTarget != null) _tacticalTarget.text = $"{name}  |  {range}  |  CLS {closingSpeed}";
            destination = $"{name}  /  {range}";
        }
        else
        {
            if (!_tactical && _tacticalTarget != null && HudLayoutEditor.IsOpen)
                _tacticalTarget.text = "TARGET  |  ---  |  CLS ---";
            if (_tacticalPlace == null || !refreshDestination) return;
            GameManager.GetLocalHQ(out FactionHQ hq);
            float distance = float.MaxValue;
            Airbase nearest = null;
            foreach (var airbase in _tacticalAirbases)
            {
                if (airbase == null || hq == null || airbase.CurrentHQ != hq || airbase.center == null) continue;
                float squared = (airbase.center.position - aircraft.transform.position).sqrMagnitude;
                if (squared >= distance) continue;
                distance = squared;
                nearest = airbase;
            }
            if (nearest != null)
                destination = $"{nearest.SavedAirbase.DisplayName}  /  {UnitConverter.DistanceReading(Mathf.Sqrt(distance))}";
        }
        if (_tacticalPlace != null) _tacticalPlace.text = destination;
    }
}
