using System.Diagnostics;

namespace UIPlus.Hangar;

// Unity objects stay on the UI thread. Yield between complete rows or slots so a large
// roster doesn't add all of its snapshot, text and layout work to the opening frame.
internal static class HangarBuildBudget
{
    internal static bool Used(long start) => (Stopwatch.GetTimestamp() - start) * 1000d / Stopwatch.Frequency >= 3d;
}
