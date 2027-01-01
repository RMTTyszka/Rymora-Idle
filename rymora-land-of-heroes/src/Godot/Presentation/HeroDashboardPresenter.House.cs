using System;
using System.Linq;
using Godot;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Housing;
using RymoraLandOfHeroes.Core.Party;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

/// <summary>The player's house in the activity list and in the map menu (Ramiro, 2027-01-01).</summary>
public partial class HeroDashboardPresenter
{
    private readonly PickerModal _permitPicker = new();

    /// <summary>What the house and permit rows show for a tile, so the list is built again when it changes.</summary>
    private string DescribeHouse(TilePosition position)
    {
        var house = _application.House is { } existing
            ? existing.Position == position ? $"{existing.BuiltTypeId}:{existing.Site?.TypeId}:{existing.Site?.Workstation}" : string.Empty
            : _application.World.CanBuildHouseAt(position) ? "can-build" : string.Empty;
        return _application.World.SellsHousePermits(position) ? $"{house}|permits:{_application.World.HousePermits.Count}" : house;
    }

    /// <summary>The kingdom sells the permission to build each size of house here (Ramiro, 2027-01-01).</summary>
    private void AddPermitActivity(bool drafting, TilePosition position)
    {
        if (!_application.World.SellsHousePermits(position))
        {
            return;
        }

        var (button, _, _) = AddRow(_activityList, "Royal Chancery", PermitSummary(), drafting ? "Add charter" : "Charters");
        button.Pressed += OpenPermits;
    }

    private string PermitSummary() =>
        $"{_application.HouseTypes.Count(_application.HasHousePermit)} of {_application.HouseTypes.Count} Building Charters owned";

    private void AddMapPermits(AddMapActivity add, GameParty party, TilePosition destination)
    {
        if (_application.World.SellsHousePermits(destination))
        {
            add("Chancery", "Royal Chancery", PermitSummary(), () => OpenMapScreen(destination, OpenPermits));
        }
    }

    /// <summary>Lists every house size with what the permit costs; choosing one buys it, or plans the purchase while drafting.</summary>
    private void OpenPermits()
    {
        if (_application.Parties.Selected is not { } party)
        {
            return;
        }

        var choices = _application.HouseTypes.Select(type => new PickerChoice(type.Id, type.Name, PermitDetail(type))).ToArray();
        _permitPicker.Open("Building Charters", choices, selectedId: null, picked => BuyPermit(party, picked!));
    }

    private string PermitDetail(HouseType type) => _application.HasHousePermit(type) ? "Owned"
        : type.PermitPrice is { } price ? _application.Config.Currency.Format(price) : "Not for sale yet";

    private void BuyPermit(GameParty party, string typeId)
    {
        var step = new PartyPlanStep(PartyPlanAction.BuyPermit, TargetId: typeId);
        if (party.Plan?.Status == PartyPlanStatus.Draft)
        {
            AddPlanStep(step);
        }
        else if (!_application.TryBuyPermit(party.Id, typeId, out var refusal))
        {
            ShowNotice(refusal!);
        }
    }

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

        return house.Site is { } site
            ? site.Workstation is { } workstation ? $"{_application.BuiltHouseType?.Name} · Installing the {workstation}"
                : house.IsBuilt ? $"{_application.BuiltHouseType?.Name} · Upgrading to {_application.SiteName}" : $"Building {_application.SiteName}"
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
