using System.Collections.Generic;
using UnityEngine;

namespace UIPlus.Hangar;

/// <summary>
/// Aircraft "family" mods (FS-20 Vortex Family, KR-67 Ifrit Family) keep one tile per family in the stock grid and
/// move the tiles of its variants into a pop-up of their own, beside a copy of the family's tile. The game still
/// lists them all. This finds which tiles were moved where, so the UI Plus lists can show every variant as a row.
/// </summary>
internal sealed class HangarFamilies
{
    // Variants by the family's tile in the grid, in the order the mod shows them.
    internal readonly Dictionary<AircraftSelectionButton, List<AircraftSelectionButton>> Variants = new();
    internal int InGrid { get; private set; }

    /// <summary>Null when a tile is somewhere this doesn't recognise: that layout belongs to the other mod.</summary>
    internal static HangarFamilies Read(Transform grid, List<AircraftSelectionButton> stock)
    {
        var result = new HangarFamilies();
        var listed = new HashSet<AircraftSelectionButton>(stock);
        var byDefinition = new Dictionary<AircraftDefinition, AircraftSelectionButton>();
        var panels = new Dictionary<Transform, List<AircraftSelectionButton>>();
        foreach (AircraftSelectionButton tile in stock)
        {
            if (tile == null || tile.definition == null) return null;
            Transform parent = tile.transform.parent;
            if (parent == grid)
            {
                result.InGrid++;
                byDefinition[tile.definition] = tile;
                continue;
            }
            // Variants switched off in the mod's settings: not on offer.
            if (parent == null || !parent.gameObject.activeSelf || !tile.gameObject.activeSelf) continue;
            if (!panels.TryGetValue(parent, out var tiles)) panels.Add(parent, tiles = new List<AircraftSelectionButton>());
            tiles.Add(tile);
        }
        foreach (var panel in panels)
        {
            AircraftSelectionButton family = null;
            foreach (Transform child in panel.Key)
                if (child.TryGetComponent(out AircraftSelectionButton copy) && !listed.Contains(copy) &&
                    copy.definition != null && byDefinition.TryGetValue(copy.definition, out family)) break;
            if (family == null || result.Variants.ContainsKey(family)) return null;
            panel.Value.Sort((a, b) => a.transform.GetSiblingIndex().CompareTo(b.transform.GetSiblingIndex()));
            result.Variants.Add(family, panel.Value);
        }
        return result;
    }
}
