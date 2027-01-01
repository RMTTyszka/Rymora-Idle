using System;
using Godot;
using RymoraLandOfHeroes.Core.Common;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

/// <summary>The player's house in the activity list and in the map menu (Ramiro, 2027-01-01).</summary>
public partial class HeroDashboardPresenter
{
    /// <summary>What the house row shows for a tile, so the list is built again when it changes.</summary>
    private string DescribeHouse(TilePosition position) => _application.House is { } house
        ? house.Position == position ? $"{house.BuiltTypeId}:{house.Site?.TypeId}" : string.Empty
        : _application.World.CanBuildHouseAt(position) ? "can-build" : string.Empty;

    private void AddHouseActivity(TilePosition position)
    {
        var description = DescribeHouseRow(position);
        if (description is null)
        {
            return;
        }

        var (button, _, _) = AddRow(_activityList, "House", description, "Open");
        button.Pressed += OpenHouse;
    }

    /// <summary>The line under "House" for the tile, or null when the tile has no house and none can be started there.</summary>
    private string? DescribeHouseRow(TilePosition position)
    {
        if (_application.House is not { } house)
        {
            return _application.World.CanBuildHouseAt(position) ? "Build a house here" : null;
        }

        if (house.Position != position)
        {
            return null;
        }

        return house.Site is { } site && _application.SiteHouseType is { } target
            ? house.IsBuilt ? $"{_application.BuiltHouseType?.Name} · Upgrading to {target.Name}" : $"Building {target.Name}"
            : _application.BuiltHouseType?.Name ?? string.Empty;
    }

    private void AddMapHouse(AddMapActivity add, GameParty party, TilePosition destination)
    {
        if (DescribeHouseRow(destination) is not { } description)
        {
            return;
        }

        var startsHere = _application.House is null;
        add("House", startsHere ? "Build a house" : "House", description.Length > 0 ? description : null,
            () => OpenHouseFromMap(party, destination, startsHere));
    }

    /// <summary>
    /// Starting a house needs the party on the tile, so from afar the menu says so instead of planning a trip; the house that exists
    /// opens like any service, with the trip planned first.
    /// </summary>
    private void OpenHouseFromMap(GameParty party, TilePosition destination, bool startsHere)
    {
        if (startsHere && party.Position != destination)
        {
            ShowNotice("The party has to be on this tile to start the house. Travel here first.");
            return;
        }

        OpenMapScreen(destination, OpenHouse);
    }
}
