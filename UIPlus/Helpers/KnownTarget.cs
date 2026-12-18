using UnityEngine;

namespace UIPlus.Helpers;

// What the player's side knows about a unit: the faction's datalink position (live while the
// unit was seen in the last few seconds, else frozen at the last sighting), as the game's own
// HUD uses. Never read an enemy's real position or velocity for display.
internal static class KnownTarget
{
    // Datalink distance; false when the faction doesn't know where the unit is.
    public static bool TryDistance(Aircraft own, Unit unit, out float metres)
    {
        metres = 0f;
        if (own == null || unit == null) return false;
        FactionHQ hq = own.NetworkHQ;
        if (hq == null || !hq.TryGetKnownPosition(unit, out GlobalPosition at)) return false;
        metres = FastMath.Distance(at, own.GlobalPosition());
        return true;
    }

    // Closing speed (m/s, + = closing), only while the track is live; stale tracks give none.
    public static bool TryClosing(Aircraft own, Unit unit, out float closing)
    {
        closing = 0f;
        if (own == null || unit == null) return false;
        FactionHQ hq = own.NetworkHQ;
        if (hq == null || !hq.IsTargetBeingTracked(unit) || !hq.TryGetKnownPosition(unit, out GlobalPosition at)) return false;
        Vector3 delta = at - own.GlobalPosition();
        if (delta.sqrMagnitude < 1f) return false;
        Vector3 targetVelocity = unit.rb != null ? unit.rb.linearVelocity : Vector3.zero;
        closing = Vector3.Dot(own.CockpitRB().linearVelocity - targetVelocity, delta.normalized);
        return true;
    }
}
