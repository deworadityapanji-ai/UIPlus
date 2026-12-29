using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UIPlus.Helpers;

/// <summary>
/// A dark outline around the whole flat HUD: numbers, icons, unit markers and lines. The game draws its HUD
/// with materials that only add light, so over a bright sky it washes out, and nothing dark can be drawn with
/// them. While this is on, texts use the normal material of their font with its outline, and sprites a shader
/// of our own (their art is bright on black, so it needs one that takes brightness as opacity). Everything
/// is put back when it is turned off. UI Plus's own texts have their halo already (TextContrast).
/// </summary>
internal static class HudShadow
{
    private sealed class Part
    {
        internal Material Original, Ours;
        internal HudOutlineEffect Effect;
    }

    private const float ScanInterval = 0.25f;   // unit markers come and go all the time
    private const string AdditiveSprite = "Unlit/AdditiveTextShader";
    private const string AdditiveText = "TextMeshPro/Distance Field Additive", NormalText = "TextMeshPro/Distance Field";

    private static readonly Dictionary<Graphic, Part> Parts = new();
    private static readonly Dictionary<Material, Material> TextMaterials = new();
    private static readonly List<Graphic> Found = new(), Gone = new();
    private static TextHalo.Strength _applied;
    private static float _nextScan;
    private static Material _sprite;
    private static bool _spriteFailed;

    internal static void Tick(GameObject customHud)
    {
        TextHalo.Strength wanted = Plugin.IsActive && Plugin.HudShadow != null ? Plugin.HudShadow.Value : TextHalo.Strength.Off;
        if (wanted != _applied)
        {
            Restore();
            _applied = wanted;
            return;   // removed outlines are only gone at the end of this frame
        }
        if (wanted == TextHalo.Strength.Off || Time.unscaledTime < _nextScan) return;
        _nextScan = Time.unscaledTime + ScanInterval;

        foreach (var entry in Parts)
            if (entry.Key == null) Gone.Add(entry.Key);
        foreach (Graphic graphic in Gone) Parts.Remove(graphic);
        Gone.Clear();

        FlightHud hud = SceneSingleton<FlightHud>.i;
        Canvas flight = hud != null ? hud.GetComponentInParent<Canvas>(true)?.rootCanvas : null;
        // The map has its own dark background, and masked materials the outline would break out of.
        DynamicMap map = SceneSingleton<DynamicMap>.i;
        Canvas mapCanvas = map != null && map.mapTransform != null ? map.mapTransform.GetComponentInParent<Canvas>(true) : null;
        if (flight != null) Scan(flight.gameObject, mapCanvas, custom: false);
        if (customHud != null) Scan(customHud, mapCanvas, custom: true);
    }

    /// <summary>A HUD text's or sprite's own material, for parts that copy the game's look.</summary>
    internal static Material OwnMaterial(TMP_Text text) =>
        text is TextMeshProUGUI ui && Parts.TryGetValue(ui, out Part part) ? part.Original : text.fontSharedMaterial;

    internal static Material OwnMaterial(Image image) =>
        Parts.TryGetValue(image, out Part part) && part.Original != null ? part.Original : image.material;

    internal static void Restore()
    {
        foreach (var (graphic, part) in Parts)
        {
            if (graphic == null) continue;
            if (part.Effect != null) Object.Destroy(part.Effect);
            if (part.Original == null) continue;
            if (graphic is TextMeshProUGUI text)
            {
                if (text.fontSharedMaterial == part.Ours) text.fontSharedMaterial = part.Original;
            }
            else graphic.material = part.Original;
        }
        Parts.Clear();
        foreach (Material material in TextMaterials.Values) Object.Destroy(material);
        TextMaterials.Clear();
        _applied = TextHalo.Strength.Off;
        _nextScan = 0f;
    }

    private static void Scan(GameObject root, Canvas mapCanvas, bool custom)
    {
        root.GetComponentsInChildren(false, Found);
        foreach (Graphic graphic in Found)
        {
            if (Parts.TryGetValue(graphic, out Part known))
            {
                // Some lines start as a plain square and are stretched later.
                if (known.Effect != null && known.Effect.Opacity > 0f && !CanOutline(graphic)) known.Effect.Set(known.Effect.Additive, 0f, 0f);
                continue;
            }
            Canvas canvas = graphic.canvas;
            if (canvas == null || (mapCanvas != null && canvas == mapCanvas)) continue;
            if (graphic is TextMeshProUGUI text) { if (!custom) AddText(text); }
            else if (graphic is Image or RawImage or Text) AddSprite(graphic, custom);
        }
        Found.Clear();
    }

    private static void AddText(TextMeshProUGUI text)
    {
        Material original = text.fontSharedMaterial;
        if (original == null || original.shader == null || original.shader.name != AdditiveText) return;
        if (!TextMaterials.TryGetValue(original, out Material ours) || ours == null)
        {
            Shader normal = Shader.Find(NormalText);
            if (normal == null) return;
            bool strong = _applied == TextHalo.Strength.Strong;
            ours = new Material(original) { name = original.name + " (UI Plus outline)", shader = normal };
            ours.SetColor(ShaderUtilities.ID_OutlineColor, new Color(0f, 0f, 0f, strong ? 0.95f : 0.65f));
            ours.SetFloat(ShaderUtilities.ID_OutlineWidth, strong ? 0.28f : 0.2f);
            // The outline grows inwards as well; thicken the letters by as much so they keep their weight.
            ours.SetFloat(ShaderUtilities.ID_FaceDilate, original.GetFloat(ShaderUtilities.ID_FaceDilate) + (strong ? 0.28f : 0.2f));
            TextMaterials[original] = ours;
        }
        text.fontSharedMaterial = ours;
        Parts.Add(text, new Part { Original = original, Ours = ours });
    }

    private static void AddSprite(Graphic graphic, bool custom)
    {
        Material material = graphic.material;
        bool additive = material != null && material.shader != null && material.shader.name == AdditiveSprite;
        // The game's other parts are panels and backgrounds. UI Plus's own bars and icons draw normally already;
        // its dark plates need no outline.
        if (!additive && (!custom || material != graphic.defaultMaterial || graphic.color.maxColorComponent < 0.25f)) return;
        var part = new Part();
        if (additive)
        {
            Material ours = SpriteMaterial();
            if (graphic is not Text && ours == null) return;
            part.Original = material;
            graphic.material = graphic is Text ? null : ours;   // a font's texture has real transparency
        }
        bool outline = CanOutline(graphic) && graphic.GetComponent<Shadow>() == null;
        if (outline || additive)
        {
            bool strong = _applied == TextHalo.Strength.Strong;
            part.Effect = graphic.gameObject.AddComponent<HudOutlineEffect>();
            part.Effect.Set(additive, outline ? strong ? 0.8f : 0.4f : 0f, strong ? 1.5f : 1f);
        }
        Parts.Add(graphic, part);
    }

    private static Material SpriteMaterial()
    {
        if (_sprite != null || _spriteFailed) return _sprite;
        try
        {
            using var stream = typeof(HudShadow).Assembly.GetManifestResourceStream("UIPlus.hudoutline.bundle");
            var bytes = new byte[stream.Length];
            for (int read = 0; read < bytes.Length;) read += stream.Read(bytes, read, bytes.Length - read);
            AssetBundle bundle = AssetBundle.LoadFromMemory(bytes);
            Shader shader = bundle.LoadAllAssets<Shader>()[0];
            bundle.Unload(false);
            if (!shader.isSupported) throw new System.NotSupportedException("this graphics card or API cannot run the shader");
            _sprite = new Material(shader) { name = "UI Plus HUD outline" };
        }
        catch (System.Exception error)
        {
            _spriteFailed = true;
            Plugin.Logger.LogWarning("The HUD outline covers texts only, its shader could not be loaded: " + error.Message);
        }
        return _sprite;
    }

    // The outline is drawn in the graphic's own units. A line made by stretching a tiny square would get one
    // hundreds of units long, so those only change material.
    private static bool CanOutline(Graphic graphic)
    {
        Vector3 scale = graphic.transform.localScale;
        return Mathf.Abs(scale.x) < 3f && Mathf.Abs(scale.y) < 3f;
    }
}
