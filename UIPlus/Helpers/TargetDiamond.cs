using NuclearOption.PhysicalHUD;
using NuclearOption.UIStyleSystem;
using UnityEngine;
using UnityEngine.UI;

namespace UIPlus.Helpers;

internal enum DiamondVisibility { Auto, Always, Hidden }

internal enum DiamondStyle { Diamond, Crosshair, Circle, CircleDot, Brackets, Dot }

/// <summary>
/// The targeting diamond (the marker in the middle of the view that targets are selected with): when it
/// shows and what it looks like. The game fades it out while the view is close to the HUD's centre, or to
/// the gun cross, which in third person happens in ordinary level flight; that is Auto. The game's own
/// marker is only made invisible, never moved or switched off, because selecting targets is measured from
/// it. On Auto with the diamond nothing is touched at all.
/// </summary>
internal static class TargetDiamond
{
    private const int TextureSize = 128;
    private const float FlatSize = 40f;   // HUD units; the shapes fill their texture

    private static readonly Texture2D[] Textures = new Texture2D[6];
    private static readonly Sprite[] Sprites = new Sprite[6];
    private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");

    private static Image _game, _ours;
    private static MeshRenderer _physical;
    private static DiamondStyle _physicalStyle;

    internal static void Tick()
    {
        DiamondVisibility visibility = Plugin.TargetDiamondVisibility.Value;
        DiamondStyle style = Plugin.TargetDiamondStyle.Value;
        CombatHUD hud = SceneSingleton<CombatHUD>.i;
        if (!Plugin.IsActive || hud == null || hud.aircraft == null
            || (visibility == DiamondVisibility.Auto && style == DiamondStyle.Diamond))
        {
            Restore();
            return;
        }
        if (LegacyHudMode.Physical)
        {
            RestoreFlat();
            TickPhysical(visibility, style);
        }
        else
        {
            RestorePhysical();
            TickFlat(hud.targetDesignator, visibility, style);
        }
    }

    internal static void Restore()
    {
        RestoreFlat();
        RestorePhysical();
    }

    // ---- flat HUD: a marker of our own on top of the game's, which stays in place but invisible ----

    private static void TickFlat(Image game, DiamondVisibility visibility, DiamondStyle style)
    {
        if (game == null) return;
        if (_game != game || _ours == null)
        {
            RestoreFlat();
            _game = game;
            _ours = new GameObject("UIPlusTargetDiamond", typeof(RectTransform)).AddComponent<Image>();
            _ours.gameObject.layer = game.gameObject.layer;
            _ours.transform.SetParent(game.transform, false);
            _ours.raycastTarget = false;
            _ours.material = HudShadow.OwnMaterial(game);
        }
        game.canvasRenderer.SetColor(Color.clear);

        bool show = visibility == DiamondVisibility.Always || (visibility == DiamondVisibility.Auto && game.enabled);
        if (_ours.enabled != show) _ours.enabled = show;
        if (!show) return;
        _ours.sprite = style == DiamondStyle.Diamond ? game.sprite : SpriteFor(style);
        _ours.rectTransform.sizeDelta = style == DiamondStyle.Diamond ? game.rectTransform.rect.size : new Vector2(FlatSize, FlatSize);
        _ours.color = visibility == DiamondVisibility.Always ? Clear : game.color;
    }

    private static void RestoreFlat()
    {
        if (_game != null) _game.canvasRenderer.SetColor(Color.white);
        if (_ours != null) Object.Destroy(_ours.gameObject);
        _game = null;
        _ours = null;
    }

    // ---- the game's 3D cockpit HUD: its marker is a textured quad, so it can be changed directly ----

    private static void TickPhysical(DiamondVisibility visibility, DiamondStyle style)
    {
        PhysicalHMDCenter centre = SceneSingleton<PhysicalHMDCenter>.i;
        MeshRenderer marker = centre != null ? centre.TargetDesignator : null;
        if (marker == null) return;
        if (_physical != marker)
        {
            RestorePhysical();
            _physical = marker;
            _physicalStyle = DiamondStyle.Diamond;
        }
        if (_physicalStyle != style)
        {
            _physicalStyle = style;
            marker.SetBaseMap(style == DiamondStyle.Diamond ? OwnTexture(marker) : TextureFor(style));
        }
        // Weapons without a HUD of their own never set the colour again, so it is written on every frame.
        if (visibility == DiamondVisibility.Hidden) marker.SetColor(Clear.WithAlpha(0f));
        else if (visibility == DiamondVisibility.Always)
        {
            marker.enabled = true;
            marker.SetColor(Clear);
        }
    }

    private static void RestorePhysical()
    {
        if (_physical != null)
        {
            _physical.SetColor(Clear);
            if (_physicalStyle != DiamondStyle.Diamond) _physical.SetBaseMap(OwnTexture(_physical));
        }
        _physical = null;
    }

    private static Texture OwnTexture(MeshRenderer marker) =>
        marker.sharedMaterial.GetTexture(BaseMap) ?? Texture2D.whiteTexture;

    private static Color Clear => ThemeManager.Active != null ? ThemeManager.Active.ColorTheme.AllClear : Color.green;

    // ---- the shapes: drawn once, white on black, as the game's HUD art is ----

    private static Sprite SpriteFor(DiamondStyle style)
    {
        ref Sprite sprite = ref Sprites[(int)style];
        if (sprite == null)
            sprite = Sprite.Create(TextureFor(style), new Rect(0, 0, TextureSize, TextureSize), new Vector2(0.5f, 0.5f), 100f);
        return sprite;
    }

    private static Texture2D TextureFor(DiamondStyle style)
    {
        ref Texture2D texture = ref Textures[(int)style];
        if (texture != null) return texture;
        texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, true)
        {
            name = "UI Plus target " + style, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear,
        };
        var pixels = new Color32[TextureSize * TextureSize];
        for (int y = 0; y < TextureSize; y++)
            for (int x = 0; x < TextureSize; x++)
            {
                float cover = DiamondShapes.Coverage(style, x + 0.5f - TextureSize * 0.5f, y + 0.5f - TextureSize * 0.5f);
                byte value = (byte)(cover * 255f);
                pixels[y * TextureSize + x] = new Color32(value, value, value, value);
            }
        texture.SetPixels32(pixels);
        texture.Apply(true, true);
        return texture;
    }
}
