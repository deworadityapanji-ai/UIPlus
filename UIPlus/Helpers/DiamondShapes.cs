using System;

namespace UIPlus.Helpers;

// How much of a pixel each targeting marker covers, for a 128 px texture measured from its middle.
internal static class DiamondShapes
{
    private const float HalfLine = 6f;

    internal static float Coverage(DiamondStyle style, float x, float y)
    {
        float ax = Math.Abs(x), ay = Math.Abs(y), r = (float)Math.Sqrt(x * x + y * y);
        return style switch
        {
            // Four ticks with an open middle, so the target stays visible.
            DiamondStyle.Crosshair => Math.Max(Bar(ax, ay, 20f, 60f), Bar(ay, ax, 20f, 60f)),
            DiamondStyle.Circle => Ring(r, 44f),
            DiamondStyle.CircleDot => Math.Max(Ring(r, 44f), Disc(r, 8f)),
            DiamondStyle.Brackets => Math.Max(Bar(ax, ay - 48f, 26f, 52f), Bar(ay, ax - 48f, 26f, 52f)),
            DiamondStyle.Dot => Disc(r, 13f),
            _ => 0f,   // the game's own diamond is not drawn here
        };
    }

    private static float Bar(float along, float across, float from, float to) =>
        Edge(along - from) * Edge(to - along) * Edge(HalfLine - Math.Abs(across));

    private static float Ring(float r, float radius) => Edge(HalfLine - Math.Abs(r - radius));
    private static float Disc(float r, float radius) => Edge(radius - r);
    private static float Edge(float inside) => Math.Max(0f, Math.Min(1f, inside + 0.5f));
}
