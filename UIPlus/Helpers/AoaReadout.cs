using System;

namespace UIPlus.Helpers;

internal static class AoaReadout
{
    // Common 0.35 legacy prefab settings.
    internal const float DefaultMinimumSpeed = 10f;
    internal const float DefaultStallAngle = 15f;
    internal const float DefaultGradientMaximum = 15f;

    internal static (float Degrees, bool Stalling)? Read(
        float verticalVelocity, float forwardVelocity, float speed, float minimumSpeed, float stallAngle)
    {
        if (!(speed > minimumSpeed)) return null;
        float degrees = MathF.Atan2(verticalVelocity, forwardVelocity) * -57.29578f;
        return (degrees, degrees > stallAngle);
    }

    internal static float GradientPosition(float degrees, float maximum) =>
        Math.Clamp(degrees / (maximum > 0f ? maximum : DefaultGradientMaximum), 0f, 1f);

    internal static string Format(float degrees) => $"{degrees:F1}\u00b0";
}
