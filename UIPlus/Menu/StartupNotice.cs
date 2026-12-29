using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UIPlus.Menu;

/// <summary>
/// A message over the main menu that the player closes: for something in their setup only they can fix.
/// Shown once per start of the game.
/// </summary>
internal sealed class StartupNotice : MonoBehaviour
{
    private string _title, _message;
    private GameObject _canvas;
    private float _menuSince = -1f;

    internal static void Show(GameObject owner, string title, string message)
    {
        var notice = owner.AddComponent<StartupNotice>();
        notice._title = title;
        notice._message = message;
    }

    private void Update()
    {
        bool menu = GameManager.gameState == GameState.Menu;
        if (_canvas != null) { if (!menu) Destroy(this); return; }
        // A moment after the menu appears, so it is not lost behind the loading screen.
        if (!menu) { _menuSince = -1f; return; }
        if (_menuSince < 0f) _menuSince = Time.realtimeSinceStartup;
        if (Time.realtimeSinceStartup - _menuSince > 1.5f) Build();
    }

    private void OnDestroy() { if (_canvas != null) Destroy(_canvas); }

    private void Build()
    {
        _canvas = new GameObject("UIPlusNotice", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        DontDestroyOnLoad(_canvas);
        Canvas canvas = _canvas.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 30000;
        CanvasScaler scaler = _canvas.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f;

        Image shade = Box(_canvas.transform, "Shade", new Color(0f, 0f, 0f, 0.6f));
        shade.rectTransform.anchorMin = Vector2.zero;
        shade.rectTransform.anchorMax = Vector2.one;
        shade.rectTransform.sizeDelta = Vector2.zero;
        Image panel = Box(shade.transform, "Panel", new Color(0.07f, 0.08f, 0.09f, 0.98f));
        panel.rectTransform.sizeDelta = new Vector2(860f, 400f);
        Label(panel.transform, _title, 34f, TextAlignmentOptions.Center, 30f, 50f);
        Label(panel.transform, _message, 24f, TextAlignmentOptions.TopLeft, 100f, 190f);
        Image back = Box(panel.transform, "OK", new Color(0.22f, 0.25f, 0.28f, 1f));
        back.rectTransform.anchorMin = back.rectTransform.anchorMax = new Vector2(0.5f, 0f);
        back.rectTransform.anchoredPosition = new Vector2(0f, 55f);
        back.rectTransform.sizeDelta = new Vector2(220f, 54f);
        Label(back.transform, "OK", 26f, TextAlignmentOptions.Center, 0f, 54f);
        Button button = back.gameObject.AddComponent<Button>();
        button.targetGraphic = back;
        button.onClick.AddListener(() => Destroy(this));
    }

    private static Image Box(Transform parent, string name, Color colour)
    {
        var box = new GameObject(name, typeof(RectTransform), typeof(Image));
        box.transform.SetParent(parent, false);
        Image image = box.GetComponent<Image>();
        image.color = colour;
        return image;
    }

    private static void Label(Transform parent, string text, float size, TextAlignmentOptions align, float top, float height)
    {
        var label = new GameObject("Text", typeof(RectTransform));
        label.transform.SetParent(parent, false);
        var tmp = label.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = size;
        tmp.alignment = align;
        tmp.color = Color.white;
        tmp.raycastTarget = false;
        RectTransform rect = tmp.rectTransform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 1f);
        rect.offsetMin = new Vector2(44f, -top - height);
        rect.offsetMax = new Vector2(-44f, -top);
    }
}
