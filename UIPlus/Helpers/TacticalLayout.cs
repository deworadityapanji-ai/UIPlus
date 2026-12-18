using System;
using System.Globalization;

namespace UIPlus.Helpers;

internal static class TacticalLayout
{
    internal const int TickStep = 5, TickCount = 25;
    internal const float TapeWidth = 560f;
    internal const int ObjectiveLimit = 3;
    private static readonly string[] Cardinals = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };

    internal static int Heading(float degrees) => Wrap((int)Math.Round(degrees));

    internal static int FirstTick(float heading) => (int)Math.Floor(heading / TickStep) * TickStep - TickCount / 2 * TickStep;

    internal static float TickX(int degree, float heading) => TapeWidth / 2f + (degree - heading) * 5f;

    internal static string TickLabel(int degree)
    {
        degree = Wrap(degree);
        if (degree % 45 == 0) return Cardinals[degree / 45];
        return degree % 15 == 0 ? degree.ToString("000", CultureInfo.InvariantCulture) : "";
    }

    internal static bool ShowObjective(bool positioned, bool hidden, bool ownFaction) => positioned && !hidden && ownFaction;

    internal static float ObjectiveProgress(float fraction) =>
        float.IsNaN(fraction) ? 0f : Math.Clamp(fraction, 0f, 1f);

    internal static string ObjectivePercent(float fraction) => ObjectiveProgress(fraction).ToString("P0", CultureInfo.InvariantCulture).Replace(" ", "");

    private static int Wrap(int degree) => (degree % 360 + 360) % 360;
}

internal sealed class TacticalBanner
{
    internal const float Duration = 2.5f;
    private float _start;

    internal string Title { get; private set; } = "";
    internal string Detail { get; private set; } = "";
    internal float? Points { get; set; }

    internal void Replace(string title, string detail, float now)
    {
        Title = title;
        Detail = detail;
        Points = null;
        _start = now;
    }

    internal bool Sample(float now, out float alpha, out float slide)
    {
        float elapsed = now - _start;
        alpha = Math.Clamp(Math.Min(elapsed / 0.16f, (Duration - elapsed) / 0.28f), 0f, 1f);
        slide = 12f * (1f - Math.Clamp(elapsed / 0.16f, 0f, 1f));
        return Title.Length > 0 && elapsed >= 0f && elapsed < Duration;
    }

    internal void Clear() => Title = "";
}

internal sealed class TacticalPulse
{
    private float? _last;
    private float _changedAt = float.NegativeInfinity;

    internal void Observe(float value, float now)
    {
        if (_last.HasValue && _last.Value != value) _changedAt = now;
        _last = value;
    }

    internal float Strength(float now) => Math.Clamp(1f - (now - _changedAt) / 0.3f, 0f, 1f);

    internal void Reset()
    {
        _last = null;
        _changedAt = float.NegativeInfinity;
    }
}
