using System;
using System.Collections.Generic;

namespace UIPlus.Hangar;

internal enum WeaponSlotStyle { BottomBar, Hybrid, PylonMarkersOnly }
internal enum PylonState { Empty, Loaded, Blocked }
internal enum PylonLabelStyle { BesideAircraft, NearPylons, Hidden }
internal enum PylonSide { None, Left, Right, Above, Below }

internal static class PylonLayout
{
    internal const WeaponSlotStyle DefaultStyle = WeaponSlotStyle.Hybrid;
    internal const PylonLabelStyle DefaultLabelStyle = PylonLabelStyle.NearPylons;

    internal readonly struct Box
    {
        internal readonly float X, Y, Width, Height;
        internal float Right => X + Width;
        internal float Top => Y + Height;

        internal Box(float x, float y, float width, float height)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }

        internal bool Overlaps(Box other, float gap = 0f) =>
            X < other.Right + gap && Right + gap > other.X && Y < other.Top + gap && Top + gap > other.Y;
    }

    internal static PylonSide Side(float dx, float dy, float scale, PylonSide old)
    {
        // Enter an outer side at 32 units and leave it at 18. Retain the vertical choice
        // through the centre dead band while the camera moves around the aircraft.
        if (dx < -(old == PylonSide.Left ? 18f : 32f) * scale) return PylonSide.Left;
        if (dx > (old == PylonSide.Right ? 18f : 32f) * scale) return PylonSide.Right;
        if (old == PylonSide.Above && dy > -12f * scale) return old;
        if (old == PylonSide.Below && dy < 12f * scale) return old;
        return dy >= 0f ? PylonSide.Above : PylonSide.Below;
    }

    internal static Box Near(float x, float y, float width, float height, float reach, PylonSide side) => side switch
    {
        PylonSide.Left => new Box(x - reach - width, y - height * 0.5f, width, height),
        PylonSide.Right => new Box(x + reach, y - height * 0.5f, width, height),
        PylonSide.Below => new Box(x - width * 0.5f, y - reach - height, width, height),
        _ => new Box(x - width * 0.5f, y + reach, width, height),
    };

    internal static Box OnSide(Box safe, float x, float y, float gap, PylonSide side)
    {
        float left = side == PylonSide.Right ? Math.Max(safe.X, x + gap) : safe.X;
        float right = side == PylonSide.Left ? Math.Min(safe.Right, x - gap) : safe.Right;
        float bottom = side == PylonSide.Above ? Math.Max(safe.Y, y + gap) : safe.Y;
        float top = side == PylonSide.Below ? Math.Min(safe.Top, y - gap) : safe.Top;
        return new Box(left, bottom, right - left, top - bottom);
    }

    internal static Box Damp(Box previous, Box target, float seconds)
    {
        float weight = 1f - (float)Math.Exp(-Math.Max(0f, seconds) / 0.08f);
        return new Box(previous.X + (target.X - previous.X) * weight, previous.Y + (target.Y - previous.Y) * weight,
            target.Width, target.Height);
    }

    internal static bool Fits(Box box, Box safe, IReadOnlyList<Box> obstacles, IReadOnlyList<Box> placed, float gap)
    {
        if (box.X < safe.X || box.Y < safe.Y || box.Right > safe.Right || box.Top > safe.Top) return false;
        for (int i = 0; i < obstacles.Count; i++)
            if (box.Overlaps(obstacles[i], gap)) return false;
        for (int i = 0; i < placed.Count; i++)
            if (box.Overlaps(placed[i], gap)) return false;
        return true;
    }

    internal static bool TryNear(Box desired, Box safe, IReadOnlyList<Box> obstacles, IReadOnlyList<Box> placed,
        float gap, out Box box)
    {
        box = default;
        if (safe.Width < desired.Width || safe.Height < desired.Height) return false;
        float x = Clamp(desired.X, safe.X, safe.Right - desired.Width);
        float y = Clamp(desired.Y, safe.Y, safe.Top - desired.Height);
        box = new Box(x, y, desired.Width, desired.Height);
        if (Fits(box, safe, obstacles, placed, gap)) return true;

        // Try successively wider offsets from the clamped position. A half-column horizontal
        // step and a full row vertically favour short lines while giving dense clusters room.
        float dx = desired.Width * 0.5f + gap, dy = desired.Height + gap;
        for (int ring = 1; ring <= 6; ring++)
        {
            float best = float.PositiveInfinity;
            for (int i = -ring; i <= ring; i++)
            for (int j = -ring; j <= ring; j++)
            {
                if (Math.Abs(i) != ring && Math.Abs(j) != ring) continue;
                float px = Clamp(x + i * dx, safe.X, safe.Right - desired.Width);
                float py = Clamp(y + j * dy, safe.Y, safe.Top - desired.Height);
                float score = (px - desired.X) * (px - desired.X) + (py - desired.Y) * (py - desired.Y);
                if (score >= best) continue;
                var candidate = new Box(px, py, desired.Width, desired.Height);
                if (!Fits(candidate, safe, obstacles, placed, gap)) continue;
                best = score;
                box = candidate;
            }
            if (!float.IsPositiveInfinity(best)) return true;
        }
        return false;
    }

    private static float Clamp(float value, float min, float max) => Math.Max(min, Math.Min(max, value));

    internal static WeaponSlotStyle Effective(WeaponSlotStyle style, bool picker, bool available) =>
        !available ? WeaponSlotStyle.BottomBar : style switch
        {
            WeaponSlotStyle.Hybrid => WeaponSlotStyle.Hybrid,
            WeaponSlotStyle.PylonMarkersOnly => picker ? WeaponSlotStyle.PylonMarkersOnly : WeaponSlotStyle.Hybrid,
            _ => WeaponSlotStyle.BottomBar,
        };

    internal static PylonState State(bool loaded, bool blocked) =>
        blocked ? PylonState.Blocked : loaded ? PylonState.Loaded : PylonState.Empty;

    internal static bool IsLeft(float screenX, float aircraftX) => screenX < aircraftX;

    internal static float PlateHeight(float space, int count, float nominal, float gap) =>
        count <= 0 ? 0f : Math.Max(0f, Math.Min(nominal, (space - (count - 1) * gap) / count));

    // The caller sorts from bottom to top. Reserve space above each item for the rest of the column.
    internal static void Arrange(float[] sorted, float[] placed, int count, float bottom, float top, float pitch)
    {
        for (int i = 0; i < count; i++)
        {
            float minimum = i == 0 ? bottom : placed[i - 1] + pitch;
            float maximum = top - (count - 1 - i) * pitch;
            placed[i] = Math.Max(minimum, Math.Min(maximum, sorted[i]));
        }
    }
}
