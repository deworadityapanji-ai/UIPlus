using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UIPlus.Helpers;

// The "Weapon range (large)" extra: a dark plate so it reads over cockpit screens and bright sky,
// with the target distance and firing hint on top, the range bar, and the limits underneath.
internal static partial class ArcadeHud
{
    private const float RangeRail = 400f;
    private static readonly Vector2 RangePlate = new(440f, 84f);
    private static RectTransform _largeRange, _largeTrack;
    private static Image _largeBand, _largeMin, _largeCaret, _largeRail;
    private static TextMeshProUGUI _largeHint, _largeDistance, _largeLimits, _largeLine;
    private static bool LargeRangeVisible => _largeRange != null && _largeRange.gameObject.activeSelf;

    private static void BuildLargeRange()
    {
        Vector2 centre = Vector2.one * 0.5f;
        _largeRange = Rect("Weapon range", _root.transform, centre, centre, Vector2.zero, RangePlate);
        Fill(_largeRange, new Color(0f, 0f, 0f, 0.6f));
        _largeTrack = Rect("Scale", _largeRange, centre, centre, Vector2.zero, RangePlate);
        _largeRail = Mark("Rail", RangeRail, 3f);
        _largeBand = Mark("NEZ", 1f, 9f);
        _largeMin = Mark("Minimum", 3f, 17f);
        _largeCaret = Mark("Target", 20f, 14f);
        _largeCaret.sprite = Triangle();
        _largeCaret.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 180f);
        _largeDistance = Label("Distance", _largeTrack, 26f, TextAlignmentOptions.Left, 24f);
        _largeHint = Label("Hint", _largeTrack, 26f, TextAlignmentOptions.Right, 24f);
        _largeLimits = Label("Limits", _largeTrack, 18f, TextAlignmentOptions.Center, -28f);
        _largeLine = Label("Line", _largeRange, 24f, TextAlignmentOptions.Center, 0f);
        _largeLine.textWrappingMode = TextWrappingModes.NoWrap;

        Image Mark(string name, float width, float height)
        {
            var rect = Rect(name, _largeTrack, centre, centre, new Vector2(0f, -4f), new Vector2(width, height));
            Fill(rect, Green);
            return rect.GetComponent<Image>();
        }

        TextMeshProUGUI Label(string name, Transform parent, float size, TextAlignmentOptions align, float y)
        {
            var label = Text(name, parent, size, align);
            var rect = label.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = centre;
            rect.sizeDelta = new Vector2(RangeRail, 32f);
            rect.anchoredPosition = new Vector2(0f, y);
            return label;
        }
    }

    private static void UpdateLargeRange(Aircraft aircraft)
    {
        const int id = HudElementPositions.LargeRange;
        var look = ElementLooks.Get(id);
        WeaponRange r = default;
        bool available = !look.Hidden && ReadRange(aircraft, out r);
        if (look.Hidden || (!available && !HudLayoutEditor.IsOpen))
        {
            if (LargeRangeVisible) _largeRange.gameObject.SetActive(false);
            return;
        }
        if (!available)
            r = new WeaponRange { HasTarget = true, NezShown = true, Min = 500f, Max = 12000f,
                Nez = 7500f, Target = 6000f, Hint = "SHOOT", Shoot = true };

        if (_largeRange == null) BuildLargeRange();
        if (!LargeRangeVisible) _largeRange.gameObject.SetActive(true);
        // Cockpit: just under the pitch ladder and PULL UP (Tactical's target line sits at -108).
        // Outside views: lower, clear of the aircraft; Dashboard and Analog have a strip there.
        bool cockpit = HudViews.Current(SceneSingleton<CameraStateManager>.i) == HudCameraView.Cockpit;
        float y = cockpit ? (_tactical ? -168f : -140f) : _minimal ? -194f : _tactical ? -218f : -325f;
        Offset(_largeRange, id, new Vector2(0f, y), 1080f / Mathf.Max(1, Screen.height));

        string alert = Hex(AlertColour());
        string hint = r.Hint ?? "";
        if (r.Shoot)
        {
            Color flash = AlertColour();
            flash.a = Mathf.PingPong(Time.unscaledTime * 4f, 0.6f) + 0.4f;
            hint = $"<color=#{ColorUtility.ToHtmlStringRGBA(flash)}>SHOOT</color>";
        }
        string limits = "MAX " + Km(r.Max) + (r.NezShown ? $"   <color={alert}>NEZ {Km(r.Nez)}</color>" : "");
        bool bar = look.Skin == 0 && r.HasTarget;
        _largeTrack.gameObject.SetActive(bar);
        _largeLine.gameObject.SetActive(!bar);
        if (!bar)
        {
            _largeLine.color = Green;
            _largeLine.text = r.HasTarget ? $"{Km(r.Target)}   {limits}   {hint}" : limits;
            _largeRange.sizeDelta = new Vector2(_largeLine.preferredWidth + 32f, 40f);
            return;
        }

        _largeRange.sizeDelta = RangePlate;
        float X(float metres) => Mathf.Clamp01(metres / r.Max) * RangeRail - RangeRail / 2f;
        float min = X(r.Min), nez = X(r.Nez);
        _largeRail.color = Faded(0.7f);
        _largeMin.color = _largeCaret.color = _largeLimits.color = _largeDistance.color = _largeHint.color = Green;
        _largeMin.rectTransform.anchoredPosition = new Vector2(min, -4f);
        _largeBand.color = AlertColour();
        _largeBand.gameObject.SetActive(r.NezShown);
        _largeBand.rectTransform.anchoredPosition = new Vector2((min + nez) / 2f, -4f);
        _largeBand.rectTransform.sizeDelta = new Vector2(Mathf.Max(0f, nez - min), 9f);
        _largeCaret.rectTransform.anchoredPosition = new Vector2(X(r.Target), 4f);
        _largeDistance.text = Km(r.Target);
        _largeHint.text = hint;
        _largeLimits.text = "MIN " + Km(r.Min) + "   " + limits;
    }
}
