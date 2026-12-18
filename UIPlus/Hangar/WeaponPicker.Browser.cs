using System;
using System.Collections.Generic;
using TMPro;
using UIPlus.Menu;
using UnityEngine;
using UnityEngine.UI;

namespace UIPlus.Hangar;

internal sealed partial class WeaponPicker
{
    private bool _browser;
    private int _columns;
    private float _categoryWidth, _cardWidth;
    private RectTransform _categories, _detailContent, _detailViewport;
    private Image _detailIcon;
    private TMP_Text _detailName, _detailStats, _detailDescription;
    private Option _detailOption, _hoverCard, _keyboardCard;
    private List<(int Row, int Column)> _cells;

    private void PlaceBrowser()
    {
        Rect area = _root.rect;
        float margin = 24f * _scale;
        float x = area.width * 0.22f;
        RectTransform side = HangarList.SidePanelRect;
        if (side != null && side.gameObject.activeInHierarchy)
        {
            side.GetWorldCorners(_slotCorners);
            x = Mathf.Max(x, _root.InverseTransformPoint(_slotCorners[2]).x - area.xMin + margin);
        }
        x = Mathf.Clamp(x, margin, area.width * 0.43f);
        float width = area.width - x - margin;
        // Narrow canvases keep all three panes, with smaller labels/cards and fewer columns.
        _scale = Mathf.Min(_scale, width / 620f);
        _panel.anchoredPosition = new Vector2(x, 18f * _scale);
        _panel.sizeDelta = new Vector2(width, area.height - 114f * _scale);
    }

    private RectTransform BuildBrowserColumns()
    {
        float width = _panel.sizeDelta.x, s = _scale;
        _categoryWidth = Mathf.Min(220f * s, width * 0.27f);
        float detailWidth = Mathf.Min(315f * s, width * 0.32f);
        float resultsWidth = width - _categoryWidth - detailWidth - 18f * s;
        float cardsWidth = resultsWidth - 26f * s;
        _columns = WeaponPickerOptions.CardColumns(cardsWidth / s);
        _cardWidth = (cardsWidth - (_columns - 1) * WeaponPickerOptions.CardGap * s) / _columns;

        string aircraft = StockLoadout.PreviewAircraft(_selector)?.definition?.unitName ?? "";
        var subtitle = HangarUi.Label(aircraft, _panel, _font, 13f * s, TitleMenuLayout.Dim);
        TitleMenu.Place(subtitle.rectTransform, TopLeft, TopLeft, new Vector2(16f, -47f) * s,
            new Vector2(width - 32f * s, 24f * s));

        _categories = HangarUi.Rect("Categories", _panel);
        _categories.anchorMin = Vector2.zero;
        _categories.anchorMax = TopLeft;
        _categories.offsetMin = Vector2.zero;
        _categories.offsetMax = new Vector2(_categoryWidth, -24f * s);
        var results = TitleMenuLayout.Paint("Results", _panel, new Color(1f, 1f, 1f, 0.015f));
        results.GetComponent<Image>().raycastTarget = true;
        HangarUi.Stretch(results, _categoryWidth, 0f, detailWidth + 18f * s, 80f * s);
        BuildDetailPane(detailWidth);
        return results;
    }

    private void BuildDetailPane(float width)
    {
        float s = _scale;
        RectTransform pane = TitleMenuLayout.Paint("Weapon details", _panel, new Color(1f, 1f, 1f, 0.025f));
        pane.GetComponent<Image>().raycastTarget = true;
        pane.anchorMin = new Vector2(1f, 0f);
        pane.anchorMax = Vector2.one;
        pane.offsetMin = new Vector2(-width - 12f * s, 10f * s);
        pane.offsetMax = new Vector2(-12f * s, -80f * s);
        _detailViewport = HangarUi.Rect("Detail viewport", pane);
        HangarUi.Stretch(_detailViewport, 12f * s, 0f, 18f * s, 0f);
        _detailViewport.gameObject.AddComponent<RectMask2D>();
        _detailContent = HangarUi.Rect("Detail content", _detailViewport);
        _detailContent.anchorMin = TopLeft;
        _detailContent.anchorMax = Vector2.one;
        _detailContent.pivot = TopLeft;
        _detailContent.sizeDelta = Vector2.zero;
        var scroll = pane.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = _detailViewport;
        scroll.content = _detailContent;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.inertia = false;
        PickerChrome.Scrollbar(pane, scroll, _accent, s, top: 6f);
        HangarWheel.Attach(scroll, pane, popup: true, always: true).Step = 36f * s;

        _detailIcon = HangarUi.Rect("Weapon image", _detailContent).gameObject.AddComponent<Image>();
        _detailIcon.preserveAspect = true;
        _detailIcon.raycastTarget = false;
        TopBand(_detailIcon.rectTransform, 12f * s, 130f * s, 10f * s);
        _detailName = DetailLabel(18f, TitleMenuLayout.Bright);
        _detailName.fontStyle = FontStyles.Bold;
        _detailStats = DetailLabel(13f, TitleMenuLayout.Dim);
        _detailDescription = DetailLabel(14f, TitleMenuLayout.Bright);
    }

    private TMP_Text DetailLabel(float size, Color color)
    {
        var label = HangarUi.Label("", _detailContent, _font, size * _scale, color);
        label.textWrappingMode = TMPro.TextWrappingModes.Normal;
        label.alignment = TextAlignmentOptions.TopLeft;
        label.overflowMode = TextOverflowModes.Overflow;
        return label;
    }

    private static void TopBand(RectTransform rect, float top, float height, float left, float right = -1f)
    {
        rect.anchorMin = TopLeft;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(left, -top - height);
        rect.offsetMax = new Vector2(-(right < 0 ? left : right), -top);
    }

    private void PlaceCardContents(Option option)
    {
        float s = _scale;
        if (option.Icon != null) TopBand(option.Icon.rectTransform, 8f * s, 59f * s, 12f * s, 28f * s);
        TopBand(option.Name.rectTransform, (option.Mount == null ? 42f : 68f) * s, 21f * s, 10f * s);
        option.Name.fontSize = 14f * s;
        TopBand(option.Info.rectTransform, 88f * s, 18f * s, 10f * s);
        option.Info.alignment = TextAlignmentOptions.MidlineLeft;
        option.Info.fontSize = 11f * s;
    }

    private void LeaveBrowserCard(Option option)
    {
        if (!_browser || Current != this || _hoverCard != option) return;
        _hoverCard = null;
        _cursorIndex = _keyboardCard != null ? _shown.IndexOf(_keyboardCard) : -1;
        ShowCursor(scrollTo: false);
        if (_cursorIndex < 0) NotifyHover(_selector, _selector.GetValue());
    }

    private void ShowBrowserDetail(Option option)
    {
        if (_detailOption == option && _detailName.text.Length > 0) return;
        _detailOption = option;
        RefreshDetailIcon();
        var mount = option?.Mount;
        var info = mount?.info;
        _detailName.text = option?.Label ?? "No weapon selected";
        _detailStats.text = "";
        _detailDescription.text = info?.description ?? "";
        if (mount != null)
        {
            var stats = new List<string> { WeaponPickerOptions.Title(option.Category.GetValueOrDefault()) };
            if (!string.IsNullOrEmpty(option.Detail)) stats.Add(option.Detail);
            if (mount.ammo > 0) stats.Add($"Count  {mount.ammo}");
            if (info != null)
            {
                if (info.costPerRound > 0f) stats.Add("Per round  " + UnitConverter.ValueReading(info.costPerRound));
                if (info.effectiveness.antiAir > 0f) stats.Add("Air effectiveness  " + info.effectiveness.antiAir.ToString("0.##"));
                if (info.effectiveness.antiSurface > 0f) stats.Add("Surface effectiveness  " + info.effectiveness.antiSurface.ToString("0.##"));
            }
            _detailStats.text = string.Join("\n", stats);
        }

        float s = _scale, y = _detailIcon.enabled ? 156f * s : 16f * s;
        float width = Mathf.Max(1f, _detailViewport.rect.width - 4f * s);
        foreach (TMP_Text label in new[] { _detailName, _detailStats, _detailDescription })
        {
            if (string.IsNullOrEmpty(label.text)) continue;
            float height = label.GetPreferredValues(label.text, width, 0f).y;
            TopBand(label.rectTransform, y, height, 2f * s);
            y += height + 12f * s;
        }
        _detailContent.sizeDelta = new Vector2(0f, y);
        _detailContent.anchoredPosition = Vector2.zero;
    }

    private void RefreshDetailIcon()
    {
        var icon = _detailOption?.Icon;
        _detailIcon.enabled = icon != null;
        if (icon == null) return;
        _detailIcon.sprite = icon.sprite;
        _detailIcon.material = icon.material;
        _detailIcon.color = Color.white;
    }
}
