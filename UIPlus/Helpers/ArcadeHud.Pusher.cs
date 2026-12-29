using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UIPlus.Helpers;

internal static partial class ArcadeHud
{
    private static bool _hasPusher, _pusherHorizontal, _pusherFollowsThrottle, _pusherCompact;
    private static RectTransform _pusherFill, _pusherNeedle;
    private static Image _pusherInk;
    private static TextMeshProUGUI _pusherText;
    private static readonly Color PusherEmpty = new(0f, 0f, 0f, 0.65f);
    private static float _pusherLength, _pusherThickness;

    private static void BuildPusherBar(RectTransform parent, Vector2 anchor, Vector2 at, float length, float thickness,
        bool horizontal, Color background, bool sharedRuler = false)
    {
        Vector2 centre = new(0.5f, 0.5f);
        Vector2 size = horizontal ? new Vector2(length, thickness) : new Vector2(thickness, length);
        RectTransform track = Rect("Pusher throttle", parent, anchor, centre, at, size);
        Fill(track, background);
        _pusherFill = Rect("Signed fill", track, centre, centre, Vector2.zero, Vector2.zero);
        Fill(_pusherFill, Faded(0.85f));
        _pusherInk = _pusherFill.GetComponent<Image>();
        if (sharedRuler)
        {
            // Keep the ruler's centre prong and ticks visible over the mirrored fill.
            track.SetAsFirstSibling();
        }
        else
        {
            // White, so neutral stands out from the fill whatever the HUD colour is.
            Vector2 tick = horizontal ? new Vector2(2f, thickness + 7f) : new Vector2(thickness + 6f, 2f);
            Fill(Rect("Zero tick", track, centre, centre, Vector2.zero, tick), Color.white);
        }
        _pusherHorizontal = horizontal;
        _pusherFollowsThrottle = sharedRuler;
        _pusherLength = length;
        _pusherThickness = thickness;
    }

    private static void BuildPusherTape(RectTransform throttle)
    {
        BuildPusherBar(throttle, new Vector2(0.5f, 0.5f), new Vector2(-TapeFillOffset, 0f), GaugeHeight,
            TapeFillWidth, false, Faded(0.24f), sharedRuler: true);
    }

    private static void BuildPusherHullStrip(RectTransform parent)
    {
        BuildPusherBar(parent, new Vector2(0f, 1f), new Vector2(HullStart + HullLength * 0.5f, -43f),
            HullLength, 8f, true, PusherEmpty);
        var caption = Text("Pusher label", parent, 11f, TextAlignmentOptions.Left);
        caption.text = "PROP";
        caption.characterSpacing = 3f;
        caption.color = Faded(0.85f);
        Pin(caption.rectTransform, new Vector2(0f, 1f), new Vector2(50f, 14f), new Vector2(0f, -36f));
        _pusherText = Text("Pusher value", parent, 13f, TextAlignmentOptions.Left);
        Pin(_pusherText.rectTransform, new Vector2(0f, 1f), new Vector2(90f, 16f),
            new Vector2(HullStart + HullLength + 18f, -35f));
    }

    // Tactical: a third row under fuel and throttle.
    private static void BuildPusherTactical(float y)
    {
        Gauge gauge = TacticalGauge("PROP", y);
        Transform row = gauge.Fill.parent;
        foreach (string part in new[] { "Track", "End", "Fill", "Level" }) row.Find(part).gameObject.SetActive(false);
        BuildPusherBar((RectTransform)row, new Vector2(0f, 0.5f), new Vector2(gauge.LevelStart + gauge.Length * 0.5f, 0f),
            gauge.Length, 6f, true, PusherEmpty);
        _pusherText = gauge.Percent;
    }

    private static void BuildPusherDial(RectTransform engine)
    {
        Sprite face = DialSprite("pusher", () =>
        {
            var art = new DialArt(96);
            art.Disc(0.94f, FaceColour);
            art.Ring(0.88f, 1f, BezelTop, BezelBottom);
            for (int angle = -60; angle <= 60; angle += 30)
                art.Tick(angle, angle == 0 ? 0.63f : 0.73f, 0.83f, 2.5f, Marking);
            return art.ToSprite("Pusher");
        });
        var dial = Rect("Pusher sub-dial", engine, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 34f), new Vector2(28f, 28f));
        Picture(dial, face);
        _pusherNeedle = NeedleOn(dial, "pusher", 9f, 2.5f, 1.05f, Marking);
        Hub(dial, 4f);
        // The needle only uses the upper half, so the caption fits inside and the number goes underneath.
        DialText(dial, "PROP", 6f, new Vector2(0f, -7f), MarkingDim, 23f);
        _pusherText = DialText(dial, "0%", 9f, new Vector2(0f, -18f), Marking, 34f);
        _pusherCompact = true;
    }

    private static void UpdatePusher(Aircraft aircraft)
    {
        if (_pusherFill == null && _pusherNeedle == null) return;
        float command = PusherAircraft.Value(aircraft);
        if (_pusherFill != null)
        {
            // The fill's centre sits halfway between zero and the commanded endpoint.
            float span = command * _pusherLength * 0.5f;
            _pusherFill.sizeDelta = _pusherHorizontal
                ? new Vector2(Mathf.Abs(span), _pusherThickness) : new Vector2(_pusherThickness, Mathf.Abs(span));
            _pusherFill.anchoredPosition = _pusherHorizontal ? new Vector2(span * 0.5f, 0f) : new Vector2(0f, span * 0.5f);
            _pusherInk.color = _pusherFollowsThrottle ? _throttle.FillImage.color
                : PusherThrottle.Reversing(command) ? CautionColour() : Green;
        }
        if (_pusherNeedle != null) Rotate(_pusherNeedle, 60f * command);
        if (_pusherText != null)
        {
            _pusherText.text = PusherThrottle.Reading(command, _pusherCompact);
            _pusherText.color = PusherThrottle.Reversing(command) ? CautionColour()
                : _pusherNeedle != null ? Marking : Green;
        }
    }
}
