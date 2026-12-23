using System.Collections.Generic;

namespace UIPlus.Hangar;

// Which weapon a pylon gets when another pylon's weapon is dropped on it. Ported from Rusty's loadout changes.
internal static class PylonCopyRules
{
    internal readonly struct Offer
    {
        internal readonly bool Exact, SameWeapon;
        internal readonly int Ammo;
        internal Offer(bool exact, bool sameWeapon, int ammo)
        {
            Exact = exact;
            SameWeapon = sameWeapon;
            Ammo = ammo;
        }
    }

    // The same rack if the pylon offers it. When snapping, otherwise the rack of the same weapon with the
    // closest count, the smaller one on a tie. -1 when nothing fits.
    internal static int Best(IReadOnlyList<Offer> offers, int ammo, bool snap)
    {
        int best = -1, bestScore = int.MaxValue;
        for (int i = 0; i < offers.Count; i++)
        {
            var offer = offers[i];
            if (offer.Exact) return i;
            if (!snap || !offer.SameWeapon || offer.Ammo <= 0 || ammo <= 0) continue;
            int score = System.Math.Abs(offer.Ammo - ammo) * 2 + (offer.Ammo > ammo ? 1 : 0);
            if (score >= bestScore) continue;
            best = i;
            bestScore = score;
        }
        return best;
    }

    // Drop owners whose linked half gets a different rack, and owners that would block a loaded pylon:
    // the game would empty that pylon without asking.
    internal static void Restrict(int[] choices, IReadOnlyList<int> owners, IReadOnlyList<object> racks,
        IReadOnlyList<bool> loaded, IReadOnlyList<IReadOnlyList<byte>> blockers)
    {
        for (int i = 0; i < choices.Length; i++)
        {
            int owner = owners[i];
            if (choices[i] < 0 || !ReferenceEquals(racks[i], racks[owner])) choices[owner] = -1;
            if (blockers[i] == null) continue;
            foreach (byte blocker in blockers[i])
                if (blocker < choices.Length && (owners[blocker] == owner || loaded[i])) choices[owners[blocker]] = -1;
        }
    }
}
