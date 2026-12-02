using System.Collections.Generic;
using UnityEngine;

namespace UIPlus.Hangar;

// Weapon icons are light line art on a solid dark backing. For the picker's rows, make a copy whose
// brightness becomes alpha, so only the drawing shows and it can be tinted. Cached per sprite.
internal static class WeaponIcons
{
    private static readonly Dictionary<Sprite, Sprite> Cache = new();

    internal static bool TryCached(Sprite source, out Sprite art)
    {
        bool ready = Cache.TryGetValue(source, out art);
        if (art == null) art = source;
        return ready;
    }

    internal static Sprite LineArt(Sprite source)
    {
        if (source == null) return null;
        if (Cache.TryGetValue(source, out Sprite cached)) return cached != null ? cached : source;
        using var timing = new UiTiming("weapon icon conversion", perf: true);
        Sprite result = null;
        Texture2D readback = null, output = null;
        RenderTexture previous = RenderTexture.active, target = null;
        try
        {
            Texture2D texture = source.texture;
            Rect rect = source.textureRect;
            int width = Mathf.RoundToInt(rect.width), height = Mathf.RoundToInt(rect.height);
            if (texture != null && width > 0 && height > 0 && width <= 2048 && height <= 2048)
            {
                // Game textures aren't CPU-readable; copy through the GPU instead.
                target = RenderTexture.GetTemporary(texture.width, texture.height, 0, RenderTextureFormat.ARGB32,
                    RenderTextureReadWrite.sRGB);
                Graphics.Blit(texture, target);
                RenderTexture.active = target;
                readback = new Texture2D(width, height, TextureFormat.RGBA32, false);
                readback.ReadPixels(new Rect(rect.x, rect.y, width, height), 0, 0);
                Color32[] pixels = readback.GetPixels32();
                // Some icons sit on a dim backing rather than pure black: treat the corners' brightness
                // as the floor so the backing never turns into a grey box.
                int floor = Mathf.Max(Mathf.Max(Light(pixels[0]), Light(pixels[width - 1])),
                    Mathf.Max(Light(pixels[(height - 1) * width]), Light(pixels[height * width - 1])));
                for (int i = 0; i < pixels.Length; i++)
                {
                    Color32 p = pixels[i];
                    int lifted = Mathf.Max(0, Light(p) - floor) * 255 / Mathf.Max(1, 255 - floor);
                    pixels[i] = new Color32((byte)lifted, (byte)lifted, (byte)lifted, 255);
                }
                int left = width, right = -1, bottom = height, top = -1;
                for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    if (Light(pixels[y * width + x]) < 18) continue;
                    left = Mathf.Min(left, x);
                    right = Mathf.Max(right, x);
                    bottom = Mathf.Min(bottom, y);
                    top = Mathf.Max(top, y);
                }
                if (right >= left && top >= bottom)
                {
                    left = Mathf.Max(0, left - 2);
                    right = Mathf.Min(width - 1, right + 2);
                    bottom = Mathf.Max(0, bottom - 2);
                    top = Mathf.Min(height - 1, top + 2);
                    int croppedWidth = right - left + 1, croppedHeight = top - bottom + 1;
                    var art = new Color32[croppedWidth * croppedHeight];
                    for (int y = bottom; y <= top; y++)
                    for (int x = left; x <= right; x++)
                    {
                        int i = y * width + x;
                        int light = Light(pixels[i]);
                        // A soft one-pixel dilation keeps fine strokes readable when downsampled.
                        int edge = 0;
                        if (x > 0) edge = Mathf.Max(edge, Light(pixels[i - 1]));
                        if (x + 1 < width) edge = Mathf.Max(edge, Light(pixels[i + 1]));
                        if (y > 0) edge = Mathf.Max(edge, Light(pixels[i - width]));
                        if (y + 1 < height) edge = Mathf.Max(edge, Light(pixels[i + width]));
                        int alpha = Mathf.Max(light * 5 / 2, edge * 3 / 4);
                        art[(y - bottom) * croppedWidth + x - left] = new Color32(255, 255, 255, (byte)Mathf.Min(255, alpha));
                    }
                    output = new Texture2D(croppedWidth, croppedHeight, TextureFormat.RGBA32, false)
                    {
                        name = source.name + " (UI Plus line art)",
                        wrapMode = TextureWrapMode.Clamp,
                    };
                    output.SetPixels32(art);
                    output.Apply(false, true);
                    result = Sprite.Create(output, new Rect(0f, 0f, croppedWidth, croppedHeight),
                        new Vector2(0.5f, 0.5f), source.pixelsPerUnit);
                    result.name = output.name;
                }
            }
        }
        catch (System.Exception error)
        {
            Plugin.Logger.LogInfo($"Weapon picker: showing the original icon for {source.name} ({error.Message}).");
        }
        finally
        {
            RenderTexture.active = previous;
            if (target != null) RenderTexture.ReleaseTemporary(target);
            if (readback != null) Object.Destroy(readback);
            if (result == null && output != null) Object.Destroy(output);
        }
        Cache[source] = result;
        return result != null ? result : source;
    }

    private static int Light(Color32 pixel) => Mathf.Max(pixel.r, Mathf.Max(pixel.g, pixel.b)) * pixel.a / 255;
}
