using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Crafting;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Housing;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.World;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Application;

/// <summary>
/// The garden ("horta") of the house (Ramiro, 2027-01-01): a seed, made from a herb at the Apothecary, is planted in a plot with a
/// Deposit step. It ripens after the time of the game config and then holds that many herbs, which gathering herbs at the house
/// harvests: the same action, test and cycle as anywhere, with the herbs of the plots instead of the terrain's. The harvested
/// herb has the level of the seed, at most the level of the house. Rare herbs cannot be planted.
/// </summary>
public sealed partial class GameApplication
{
    /// <summary>The destination a Deposit step names for planting seeds.</summary>
    public const string GardenDestination = "garden";

    private const string GardenEmptyReason = "The garden has no ripe herb left to harvest.";

    private static bool IsGardenDeposit(PartyPlanStep deposit) =>
        string.Equals(deposit.TargetId, GardenDestination, StringComparison.OrdinalIgnoreCase);

    /// <summary>How many plots the finished house has.</summary>
    public int GardenPlots => BuiltHouseType?.GardenPlots ?? 0;

    /// <summary>The highest level a herb of the garden can have: the level of the finished house, which is its type's lowest material level.</summary>
    public int GardenLevel => BuiltHouseType?.MinimumMaterialLevel ?? 0;

    /// <summary>The finished house, when it stands on <paramref name="position"/> with a garden.</summary>
    private PlayerHouse? GardenHouseAt(TilePosition position) =>
        House is { IsBuilt: true } house && house.Position == position && GardenPlots > 0 ? house : null;

    /// <summary>The herb a seed grows, or null when <paramref name="stack"/> is not a seed or its herb is not known.</summary>
    public MaterialItem? GetSeedHerb(Item stack) =>
        !string.IsNullOrWhiteSpace(stack.Id) && _items.TryGet(stack.Id, out var template) && template.Has(ItemUses.Seed)
        && Recipes.FirstOrDefault(recipe => recipe.Workshop == Workshop.Apothecary && recipe.MaterialId is not null
            && string.Equals(recipe.ProductItemId, stack.Id, StringComparison.OrdinalIgnoreCase))?.MaterialId is { } herbId
            ? World.FindHerb(herbId)
            : null;

    /// <summary>One plot of the garden, for the house screen.</summary>
    public sealed record GardenPlotView(string Herb, int Level, bool IsRipe, int HerbsLeft, float SecondsToRipen);

    /// <summary>What grows in each planted plot, in the order they were planted.</summary>
    public IReadOnlyList<GardenPlotView> GetGarden() => (House?.Garden ?? []).Select(plot =>
    {
        var herb = World.FindHerb(plot.HerbId);
        var left = plot.HerbsLeft(PlayTimeSeconds, Config.Houses.GardenGrowthSeconds, Config.Houses.GardenYield);
        var seconds = (float)Math.Max(0, plot.PlantedAtSeconds + Config.Houses.GardenGrowthSeconds - PlayTimeSeconds);
        return new GardenPlotView(herb?.Name ?? plot.HerbId, HerbLevelOf(plot), seconds <= 0, left, seconds);
    }).ToArray();

    /// <summary>The level a plot's herbs have: the seed's, limited by the level of the house.</summary>
    private int HerbLevelOf(GardenPlot plot) => Math.Min(plot.SeedLevel, GardenLevel);

    private string? PlantSeeds(GameParty party, PlayerHouse house, Creature giver, Item item, int units)
    {
        if (!house.IsBuilt || GardenPlots == 0)
        {
            return "The house has no garden.";
        }

        if (GetSeedHerb(item) is not { } herb)
        {
            return $"{item.Name} is not a seed.";
        }

        if (herb.IsRare)
        {
            return $"{herb.Name} is rare and cannot be planted.";
        }

        var planted = Math.Min(units, GardenPlots - house.Garden.Count);
        if (planted <= 0)
        {
            return "The garden has no empty plot.";
        }

        var taken = giver.Inventory.TakeItem(item.Key, item.Level, planted)!;
        for (var index = 0; index < planted; index++)
        {
            house.Plant(new GardenPlot(herb.Id, item.Level, PlayTimeSeconds));
        }

        RecordItem(party, ActivityEventKind.SeedPlanted, item, planted, HeroOf(party, giver));
        return null;
    }

    /// <summary>Whether gathering <paramref name="action"/> at <paramref name="position"/> harvests the garden of the house.</summary>
    private bool IsGardenHarvest(TilePosition position, PartyActionType action) =>
        action == PartyActionType.GatherHerbs && GardenHouseAt(position) is not null;

    /// <summary>Whether <paramref name="action"/> can be offered at <paramref name="position"/>: the tile's hazard gives it materials, or it is the garden's harvest.</summary>
    public bool OffersGathering(TilePosition position, PartyActionType action) =>
        IsGardenHarvest(position, action) || World.GetHazardTable(position, action) is not null;

    /// <summary>What <paramref name="action"/> can collect at <paramref name="position"/> now, or null when the player picks the material.</summary>
    private IReadOnlyList<MaterialItem>? GetGatheringMaterialsAt(TilePosition position, PartyActionType action) =>
        IsGardenHarvest(position, action) ? RipeHerbs(GardenHouseAt(position)!).Select(ripe => ripe.Herb).Distinct().ToArray()
            : World.GetGatheringMaterials(position, action);

    /// <summary>The material one cycle collects: the herb of the oldest plot that has some left in the garden, otherwise what the tile gives.</summary>
    private MaterialItem? SelectGatheredMaterialAt(TilePosition position, PartyActionType action, Action<RollResult> recordRoll) =>
        IsGardenHarvest(position, action) ? RipeHerbs(GardenHouseAt(position)!).Select(ripe => ripe.Herb).FirstOrDefault()
            : World.SelectGatheredMaterial(position, action, _randomSource, recordRoll);

    private IEnumerable<(GardenPlot Plot, MaterialItem Herb)> RipeHerbs(PlayerHouse house) => house.Garden
        .Where(plot => plot.HerbsLeft(PlayTimeSeconds, Config.Houses.GardenGrowthSeconds, Config.Houses.GardenYield) > 0)
        .Select(plot => (Plot: plot, Herb: World.FindHerb(plot.HerbId)))
        .Where(ripe => ripe.Herb is not null)
        .Select(ripe => (ripe.Plot, Herb: ripe.Herb! with { Level = HerbLevelOf(ripe.Plot) }));

    /// <summary>Takes one <paramref name="herb"/> from the oldest plot that has it ripe; false when no plot has it any more.</summary>
    private bool HarvestGarden(TilePosition position, MaterialItem herb)
    {
        if (GardenHouseAt(position) is not { } house
            || RipeHerbs(house).FirstOrDefault(ripe => ripe.Herb == herb) is not { Plot: { } plot })
        {
            return false;
        }

        plot.Harvest();
        if (plot.Harvested >= Config.Houses.GardenYield)
        {
            house.Clear(plot);
        }

        return true;
    }
}
