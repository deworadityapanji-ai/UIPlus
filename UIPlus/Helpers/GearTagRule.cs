namespace UIPlus.Helpers;

internal enum GearTagPosition { Retracted, Extended, Moving, Other }
internal enum GearTag { Hidden, Down, InTransit, Overspeed }

internal static class GearTagRule
{
    internal static (GearTag gear, bool brake) Read(GearTagPosition position, float speed,
        float speedLimit, float throttle, float brake)
    {
        if (position == GearTagPosition.Extended)
            return (speed > speedLimit ? GearTag.Overspeed : GearTag.Down,
                (speed < 1f && throttle < 0.1f) || brake > 0.02f);

        return (position switch
        {
            GearTagPosition.Retracted => GearTag.Hidden,
            GearTagPosition.Moving => GearTag.InTransit,
            _ => GearTag.Down,
        }, false);
    }
}
