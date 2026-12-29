using NuclearOption.Networking;
using System.Collections.Generic;
using UnityEngine;

namespace UIPlus.Hangar;

// Read the inventory's rows, including unavailable ones. The view never supplies inventory data to the game.
internal sealed class HangarAircraft
{
    internal readonly AircraftSelectionButton Source;
    internal readonly AircraftDefinition Definition;
    internal readonly string Name, Code, NameKey, CodeKey;
    internal readonly Sprite Icon;
    internal readonly HangarUnitKind Kind;
    internal readonly HangarRole Role;
    internal readonly int Rank;
    internal readonly float Price;
    internal int Owned, Stock;
    internal bool Available, Selected, MeetsRank, Affordable;
    // Set on the tile a family mod uses to open its variants: that mod colours it for the whole family.
    internal readonly AircraftSelectionMenu FamilyMenu;
    internal bool OpensFamily => FamilyMenu != null;
    internal bool Locked => !Available || (Owned == 0 && !Affordable && !MeetsRank);

    internal HangarAircraft(AircraftSelectionButton source, IReadOnlyDictionary<string, HangarRole> overrides,
        AircraftSelectionMenu familyMenu = null)
    {
        Source = source;
        FamilyMenu = familyMenu;
        Definition = source.definition;
        Name = Definition.unitName ?? "";
        Code = Definition.code ?? "";
        NameKey = HangarListOptions.SearchKey(Name);
        CodeKey = HangarListOptions.SearchKey(Code);
        Icon = Definition.mapIcon;
        Rank = Definition.aircraftParameters.rankRequired;
        Price = Definition.value;
        GameObject prefab = Definition.unitPrefab;
        Kind = prefab != null && prefab.GetComponent<Ship>() != null ? HangarUnitKind.Sea :
            prefab != null && prefab.GetComponent<GroundVehicle>() != null ? HangarUnitKind.Ground :
            prefab != null && prefab.GetComponent<Aircraft>() is Aircraft aircraft &&
                aircraft.GetControlsFilter() is HeloControlsFilter ? HangarUnitKind.Helicopter :
            HangarUnitKind.Aircraft;
        RoleIdentity role = Definition.roleIdentity;
        Role = HangarListOptions.OverrideRole(overrides, Code, Name,
            HangarListOptions.RoleOf(Kind, role.antiAir, role.antiSurface, Definition.typeIdentity.strategic, role.antiRadar));
    }

    internal void Refresh(Player player, AircraftDefinition selected)
    {
        Owned = player.OwnedAirframeTypeCount(Definition, includeReserved: true);
        Stock = player.HQ?.GetUnitSupply(Definition) ?? 0;
        Available = OpensFamily ? FamilyMenu.CanFlyAircraft(Definition) : Source.CheckAvailable();
        Selected = Definition == selected;
        MeetsRank = player.PlayerRank >= Rank;
        Affordable = player.Allocation > Price;
    }

    // The game's own tile colours (AircraftSelectionButton.SetColor), for this aircraft alone.
    internal Color StockColour => Owned > 0 ? (Available ? Color.green : Color.yellow) : Available ? Color.white : Color.grey;
}
