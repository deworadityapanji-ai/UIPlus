using TMPro;
using UIPlus.Menu;
using UnityEngine;

namespace UIPlus.Hangar;

internal sealed partial class PylonMarkers
{
    private RectTransform _stockInfo, _aircraftDescription;
    private CanvasGroup _stockInfoGroup;
    private bool _ownInfoGroup, _infoHidden, _infoRaycasts;
    private float _infoAlpha;
    private TMP_Text _descriptionText;

    private void ShowBrowserDescription(bool hide)
    {
        hide &= _stockInfo != null;
        if (!hide)
        {
            if (!_infoHidden) return;
            if (_stockInfoGroup != null)
            {
                _stockInfoGroup.alpha = _infoAlpha;
                _stockInfoGroup.blocksRaycasts = _infoRaycasts;
            }
            _infoHidden = false;
            HangarList.SetSideDescription(null);
            SetActive(_aircraftDescription, false);
            return;
        }

        string description = _aircraft != null ? _aircraft.definition?.description : null;
        bool inSideList = HangarList.SetSideDescription(description);
        if (!inSideList && !string.IsNullOrEmpty(description))
        {
            if (_aircraftDescription == null) BuildAircraftDescription();
            if (_descriptionText.text != description) _descriptionText.text = description;
        }
        SetActive(_aircraftDescription, !inSideList && !string.IsNullOrEmpty(description));

        if (_infoHidden) return;
        if (_stockInfoGroup == null)
        {
            _stockInfoGroup = _stockInfo.GetComponent<CanvasGroup>();
            _ownInfoGroup = _stockInfoGroup == null;
            if (_ownInfoGroup) _stockInfoGroup = _stockInfo.gameObject.AddComponent<CanvasGroup>();
        }
        _infoAlpha = _stockInfoGroup.alpha;
        _infoRaycasts = _stockInfoGroup.blocksRaycasts;
        _stockInfoGroup.alpha = 0f;
        _stockInfoGroup.blocksRaycasts = false;
        _infoHidden = true;
    }

    private void BuildAircraftDescription()
    {
        // Use the stock description's bay so the text stays clear of livery, stats and flight controls.
        _aircraftDescription = TitleMenuLayout.Paint("UI Plus aircraft description", _bottom,
            new Color(0.02f, 0.03f, 0.04f, 0.92f));
        _aircraftDescription.anchorMin = _stockInfo.anchorMin;
        _aircraftDescription.anchorMax = _stockInfo.anchorMax;
        _aircraftDescription.pivot = _stockInfo.pivot;
        _aircraftDescription.offsetMin = _stockInfo.offsetMin + new Vector2(10f, 10f);
        float height = Mathf.Clamp(_stockInfo.rect.height - 10f, 1f, 64f);
        _aircraftDescription.offsetMax = new Vector2(_stockInfo.offsetMax.x - 10f,
            _aircraftDescription.offsetMin.y + height -
            (_stockInfo.anchorMax.y - _stockInfo.anchorMin.y) * _bottom.rect.height);
        var font = _stockInfo.GetComponentInChildren<TMP_Text>(true) ?? _stock.Livery?.captionText;
        _descriptionText = HangarUi.Label("", _aircraftDescription, font, 13f, TitleMenuLayout.Dim);
        _descriptionText.textWrappingMode = TMPro.TextWrappingModes.Normal;
        _descriptionText.overflowMode = TextOverflowModes.Ellipsis;
        HangarUi.Stretch(_descriptionText.rectTransform, 10f, 4f, 10f, 4f);
    }

    private void ReleaseBrowserDescription()
    {
        if (_aircraftDescription != null) Destroy(_aircraftDescription.gameObject);
        if (_ownInfoGroup && _stockInfoGroup != null) Destroy(_stockInfoGroup);
        _aircraftDescription = null;
        _descriptionText = null;
        _stockInfoGroup = null;
        _ownInfoGroup = false;
        _stockInfo = null;
    }
}
