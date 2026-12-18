using System;

namespace UIPlus.Helpers;

public enum HudBootMode { Full, Quick, Off }
internal enum HudBootStage { Delay, Ladder, Tape, Index, Screen, Instruments, Hold, Complete }

// PhysicalLoadingScreen's durations and ordering, independent of Unity for unit tests.
internal static class HudBootMath
{
    internal static float ClockwiseAngle(float x, float y)
    {
        double turn = Math.PI * 2;
        return (float)((Math.Atan2(x, y) + Math.PI / 2 + turn) % turn);
    }

    internal static float Duration(int count) => 0.5f + 0.6f + 0.6f + 0.4f + 0.45f + Math.Max(0, count) * 0.2f + 0.25f;
    internal static float Speed(HudBootMode mode) => mode == HudBootMode.Quick ? 2f : 1f;
    internal static float Ease(float value)
    {
        float p = Math.Max(0, Math.Min(1, value));
        return 1 - (1 - p) * (1 - p) * (1 - p);
    }

    internal static HudBootStage Stage(float time, int count, out float progress, out int instrument)
    {
        instrument = -1;
        time = Math.Max(0, time);
        for (int i = 0; i < 7; i++)
        {
            float duration = i switch { 0 => 0.5f, 1 or 2 => 0.6f, 3 => 0.4f, 4 => 0.45f, 5 => Math.Max(0, count) * 0.2f, _ => 0.25f };
            if (time < duration)
            {
                progress = time / duration;
                if (i == (int)HudBootStage.Instruments)
                {
                    instrument = Math.Min(count - 1, (int)(time / 0.2f));
                    progress = (time - instrument * 0.2f) / 0.2f;
                }
                return (HudBootStage)i;
            }
            time -= duration;
        }
        progress = 1;
        return HudBootStage.Complete;
    }

    internal static float Reveal(HudBootStage stage, float progress, int instrument, HudBootStage part, int order)
    {
        if (stage < part) return 0;
        if (stage > part) return 1;
        if (part != HudBootStage.Instruments) return Ease(progress);
        return order < instrument ? 1 : order > instrument ? 0 : Ease(progress);
    }
}
