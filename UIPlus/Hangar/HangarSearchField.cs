using TMPro;
using UIPlus.Menu;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UIPlus.Hangar;

// Keep TMP's editing, IME and clipboard handling. Search commands run after it has processed the key.
internal sealed class HangarSearchField : TMP_InputField
{
    private HangarList _session;

    internal static HangarSearchField Create(HangarList session, RectTransform parent, TMP_Text font)
    {
        RectTransform frame = TitleMenuLayout.Paint("Search aircraft", parent, new Color(0.09f, 0.11f, 0.14f, 0.96f));
        frame.gameObject.SetActive(false);
        var field = frame.gameObject.AddComponent<HangarSearchField>();
        field._session = session;
        field.targetGraphic = frame.GetComponent<Image>();
        field.targetGraphic.raycastTarget = true;
        field.transition = Transition.None;
        field.navigation = new Navigation { mode = Navigation.Mode.Explicit };
        field.lineType = LineType.SingleLine;
        field.richText = false;
        field.characterLimit = 120;
        field.restoreOriginalTextOnEscape = false;
        var viewport = new GameObject("Text viewport", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
        viewport.SetParent(frame, false);
        HangarUi.Stretch(viewport, 10f, 3f, 10f, 3f);
        field.textViewport = viewport;
        var hint = HangarUi.Label("Search aircraft (/ or Ctrl+F)", viewport, font, 13f, TitleMenuLayout.Dim);
        var text = HangarUi.Label("", viewport, font, 13f, TitleMenuLayout.Bright);
        text.overflowMode = TextOverflowModes.Overflow;
        HangarUi.Stretch(hint.rectTransform);
        HangarUi.Stretch(text.rectTransform);
        field.placeholder = hint;
        field.textComponent = text;
        field.onValueChanged.AddListener(session.Filter);
        session.BindSearch(field);
        frame.gameObject.SetActive(true);
        return field;
    }

    internal void SetScale(float scale)
    {
        textComponent.fontSize = ((TMP_Text)placeholder).fontSize = 13f * scale;
        HangarUi.Stretch(textViewport, 6f * scale, 1f * scale, 6f * scale, 1f * scale);
    }

    public override void OnUpdateSelected(BaseEventData eventData)
    {
        if (!isFocused)
        {
            base.OnUpdateSelected(eventData);
            return;
        }
        bool escape = Input.GetKeyDown(KeyCode.Escape);
        bool enter = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
        base.OnUpdateSelected(eventData);
        if (escape || (enter && !isFocused)) _session.SearchKey(escape, enter);
    }

    protected override void OnDisable()
    {
        _session?.ClearEscape();
        base.OnDisable();
    }
}

internal static class HangarUi
{
    internal static RectTransform Rect(string name, Transform parent)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    internal static void Stretch(RectTransform rect, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(left, bottom);
        rect.offsetMax = new Vector2(-right, -top);
    }

    internal static TMP_Text Label(string text, Transform parent, TMP_Text font, float size, Color colour)
    {
        var label = Rect("Label", parent).gameObject.AddComponent<TextMeshProUGUI>();
        label.font = font.font;
        label.fontSharedMaterial = font.fontSharedMaterial;
        label.fontSize = size;
        label.text = text;
        label.color = colour;
        label.alignment = TextAlignmentOptions.MidlineLeft;
        label.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Ellipsis;
        label.raycastTarget = false;
        return label;
    }
}
