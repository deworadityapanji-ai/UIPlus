using System;

namespace UIPlus.Hangar;

internal static class HangarBottomOptions
{
    internal readonly struct Span
    {
        internal readonly float Left, Right;
        internal float Width => Right - Left;
        internal Span(float left, float right) { Left = left; Right = right; }
    }

    // Offsets along X depend only on these two fields when anchors and pivot are untouched.
    internal readonly struct Horizontal
    {
        internal readonly float Position, Size;
        internal Horizontal(float position, float size) { Position = position; Size = size; }

        // Leave the vertical layout exactly as the current stock pass set it.
        internal (float PositionX, float PositionY, float SizeX, float SizeY) WithVertical(float positionY, float sizeY) =>
            (Position, positionY, Size, sizeY);

        internal static Horizontal Fit(Span bounds, Span parent, float anchorMin, float anchorMax, float pivot, float scale)
        {
            float anchor = parent.Left + parent.Width * (anchorMin + (anchorMax - anchorMin) * pivot);
            return new Horizontal(bounds.Left + bounds.Width * pivot - anchor,
                bounds.Width / scale - parent.Width * (anchorMax - anchorMin));
        }
    }

    internal static Span LeftColumn(float canvasLeft, float listWidth) => new(canvasLeft, canvasLeft + listWidth);

    internal static Span Middle(Span stock, Span oldLeft, Span left, float statsLeft)
    {
        float start = left.Right + Math.Max(0f, stock.Left - oldLeft.Right);
        return new Span(start, Math.Min(stock.Right, statsLeft));
    }

    internal static Span KeepInsets(Span item, Span oldParent, Span newParent) =>
        new(newParent.Left + item.Left - oldParent.Left, newParent.Right - (oldParent.Right - item.Right));

    internal static float SlotScale(float width, int count, float spacing, float padding, float totalMin) =>
        totalMin <= 0f ? 1f : Math.Min(1f, Math.Max(0f, width - padding - Math.Max(0, count - 1) * spacing) / totalMin);

    internal static (float Height, float Row, bool Hint) PresetFit(float available)
    {
        float height = Math.Max(0f, Math.Min(80f, available));
        float row = Math.Max(0f, Math.Min(25f, height - 28f));
        return (height, row, height >= 68f);
    }
}
