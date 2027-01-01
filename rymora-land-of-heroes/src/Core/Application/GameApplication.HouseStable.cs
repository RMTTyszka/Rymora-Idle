using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Housing;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.World;

namespace RymoraLandOfHeroes.Core.Application;

/// <summary>
/// The stable ("estábulo") of the house (Ramiro, 2027-01-01): a house type that raises animals has one. The tamed animals and mounts
/// kept there make the materials their creature record lists, at the rate of the game config, up to a stock; Collect from the stable,
/// a gathering action tested with Animal Taming, takes them into a backpack. Training an animal also needs the stable.
/// </summary>
public sealed partial class GameApplication
{
    private const string StableEmptyReason = "The stable has no material ready to collect.";

    /// <summary>Whether the finished house has a stable.</summary>
    public bool HasStable => BuiltHouseType is { RaisesAnimals: true };

    private PlayerHouse? StableHouseAt(TilePosition position) =>
        House is { IsBuilt: true } house && house.Position == position && HasStable ? house : null;

    private static IEnumerable<Creature> KeptCreatures(PlayerHouse house) => house.KeptAnimals.Select(animal => animal.Creature).Concat(house.KeptMounts);

    private IReadOnlyList<MaterialItem> StableMaterialsOf(Creature creature) =>
        creature.TemplateId is { } id ? _monsterOf(id)?.StableMaterials ?? [] : [];

    /// <summary>A material without a level in the catalog (wool) has the level of the creature that made it.</summary>
    private static MaterialItem StableProduct(MaterialItem material, Creature creature) =>
        material.Kind is { } kind && kind.HasCatalogLevel() ? material : material with { Level = creature.Level };

    private float SecondsPerStableUnit => 3_600f / Config.Houses.StableUnitsPerHour;

    private int StableStockOf(PlayerHouse house, Creature creature) =>
        StableMaterialsOf(creature).Count == 0 || !house.StableClocks.TryGetValue(creature.Id, out var since)
            ? 0
            : Math.Clamp((int)Math.Floor((PlayTimeSeconds - since) / SecondsPerStableUnit), 0, Config.Houses.StableStock);

    /// <summary>One kept creature that makes materials, for the house screen.</summary>
    public sealed record StableCreatureView(string Name, IReadOnlyList<string> Materials, int Ready);

    /// <summary>The kept creatures that make materials and how many units each has ready; empty without a stable.</summary>
    public IReadOnlyList<StableCreatureView> GetStable() => House is { } house && HasStable
        ? KeptCreatures(house).Where(creature => StableMaterialsOf(creature).Count > 0)
            .Select(creature => new StableCreatureView(creature.Name, StableMaterialsOf(creature).Select(material => material.Name).ToArray(),
                StableStockOf(house, creature))).ToArray()
        : [];

    private IReadOnlyList<MaterialItem> StableMaterialsReady(PlayerHouse house) => KeptCreatures(house)
        .Where(creature => StableStockOf(house, creature) > 0)
        .SelectMany(creature => StableMaterialsOf(creature).Select(material => StableProduct(material, creature)))
        .Distinct().ToArray();

    /// <summary>The material of one cycle: the first kept creature with stock gives one of its materials, each as likely as the others.</summary>
    private MaterialItem? SelectStableMaterial(PlayerHouse house, Action<RollResult> recordRoll)
    {
        if (KeptCreatures(house).FirstOrDefault(creature => StableStockOf(house, creature) > 0) is not { } creature)
        {
            return null;
        }

        var materials = StableMaterialsOf(creature);
        var roll = materials.Count == 1 ? 1 : _randomSource.NextInclusive(1, materials.Count);
        var material = StableProduct(materials[roll - 1], creature);
        if (materials.Count > 1)
        {
            recordRoll(new RollResult(RollKind.MaterialSelection, roll, 1, materials.Count, Subject: material.Name));
        }

        return material;
    }

    /// <summary>Takes one unit of <paramref name="material"/> from the first kept creature that has it ready; false when none does.</summary>
    private bool CollectFromStable(PlayerHouse house, MaterialItem material)
    {
        var creature = KeptCreatures(house).FirstOrDefault(kept => StableStockOf(house, kept) > 0
            && StableMaterialsOf(kept).Any(product => StableProduct(product, kept) == material));
        if (creature is null)
        {
            return false;
        }

        var since = house.StableClocks[creature.Id];
        var oldest = PlayTimeSeconds - Config.Houses.StableStock * SecondsPerStableUnit;
        house.SetStableClock(creature.Id, Math.Max(since, oldest) + SecondsPerStableUnit);
        return true;
    }
}
