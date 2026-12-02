using System;
using TMPro;
using UIPlus.Menu;
using UnityEngine;
using UnityEngine.UI;

namespace UIPlus.Hangar;

// Shared search and scrollbar styling. Each picker owns its own data, selection and lifecycle.
internal static class PickerChrome
{
    internal static TMP_InputField Search(RectTransform panel, TMP_Text font, string hint, float s, float pad,
        Action<string> changed)
    {
        var frame = TitleMenuLayout.Paint("Search", panel, new Color(1f, 1f, 1f, 0.035f));
        frame.anchorMin = new Vector2(0f, 1f);
        frame.anchorMax = Vector2.one;
        frame.offsetMin = new Vector2(pad, -88f * s);
        frame.offsetMax = new Vector2(-pad, -56f * s);
        frame.gameObject.SetActive(false);
        var field = frame.gameObject.AddComponent<TMP_InputField>();
        field.targetGraphic = frame.GetComponent<Image>();
        field.targetGraphic.raycastTarget = true;
        field.transition = Selectable.Transition.None;
        field.lineType = TMP_InputField.LineType.SingleLine;
        field.richText = false;
        field.characterLimit = 60;
        field.restoreOriginalTextOnEscape = false;
        var viewport = HangarUi.Rect("Text viewport", frame);
        viewport.gameObject.AddComponent<RectMask2D>();
        HangarUi.Stretch(viewport, 8f * s, 1f * s, 8f * s, 1f * s);
        field.textViewport = viewport;
        var placeholder = HangarUi.Label(hint, viewport, font, 14f * s, TitleMenuLayout.Dim);
        var text = HangarUi.Label("", viewport, font, 14f * s, TitleMenuLayout.Bright);
        text.overflowMode = TextOverflowModes.Overflow;
        HangarUi.Stretch(placeholder.rectTransform);
        HangarUi.Stretch(text.rectTransform);
        field.placeholder = placeholder;
        field.textComponent = text;
        var line = TitleMenuLayout.Paint("Underline", frame, new Color(1f, 1f, 1f, 0.28f));
        line.anchorMin = Vector2.zero;
        line.anchorMax = new Vector2(1f, 0f);
        line.pivot = new Vector2(0.5f, 0f);
        line.sizeDelta = new Vector2(0f, s);
        field.onValueChanged.AddListener(value => changed(value));
        frame.gameObject.SetActive(true);
        return field;
    }

    internal static void Scrollbar(RectTransform panel, ScrollRect scroll, Color accent, float s,
        float top = WeaponPickerOptions.Header, float bottom = WeaponPickerOptions.Bottom)
    {
        var track = TitleMenuLayout.Paint("Scroll track", panel, new Color(1f, 1f, 1f, 0.10f));
        track.anchorMin = new Vector2(1f, 0f);
        track.anchorMax = Vector2.one;
        track.offsetMin = new Vector2(-12f * s, bottom * s);
        track.offsetMax = new Vector2(-8f * s, -top * s);
        track.GetComponent<Image>().raycastTarget = true;
        var slide = HangarUi.Rect("Scroll area", track);
        HangarUi.Stretch(slide);
        var handle = TitleMenuLayout.Paint("Scroll handle", slide, accent);
        handle.GetComponent<Image>().raycastTarget = true;
        HangarUi.Stretch(handle);
        var bar = track.gameObject.AddComponent<Scrollbar>();
        bar.handleRect = handle;
        bar.targetGraphic = handle.GetComponent<Image>();
        bar.direction = UnityEngine.UI.Scrollbar.Direction.BottomToTop;
        bar.transition = Selectable.Transition.None;
        bar.navigation = new Navigation { mode = Navigation.Mode.None };
        scroll.verticalScrollbar = bar;
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
    }
}
