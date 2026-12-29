using UnityEngine;

namespace UIPlus.Helpers;

internal static class OutlineFade
{
    /// <summary>
    /// The same colour at full brightness, with the brightness it had as opacity. Black becomes invisible. The
    /// square root keeps dimmed parts that are meant to be seen, like the grey gun cross, readable.
    /// </summary>
    internal static Color32 FromAdditive(Color32 colour)
    {
        int brightest = Mathf.Max(colour.r, Mathf.Max(colour.g, colour.b));
        if (brightest == 255) return colour;
        if (brightest == 0) return new Color32(0, 0, 0, 0);
        return new Color32((byte)(colour.r * 255 / brightest), (byte)(colour.g * 255 / brightest),
            (byte)(colour.b * 255 / brightest), (byte)(colour.a * Mathf.Sqrt(brightest / 255f)));
    }

    internal static byte OutlineAlpha(byte alpha, float opacity) => (byte)(alpha * Mathf.Clamp01(opacity));
}
