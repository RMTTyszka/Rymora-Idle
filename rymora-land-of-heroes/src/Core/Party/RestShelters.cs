using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.Core.Party;

/// <summary>The shelter a Rest outside a Safe place runs under: the item and the level that sets the reduction. It is what a save keeps.</summary>
public sealed record RestShelterCover(string ItemId, int Level);

/// <summary><paramref name="Quantity"/> units of one shelter stack that <paramref name="Carrier"/> holds.</summary>
public sealed record ShelterUnits(Creature Carrier, string ItemId, int Level, int Quantity);

/// <summary>The units a party would use up to rest outside a Safe place, and what they give.</summary>
public sealed record RestShelterPlan(RestShelterCover Cover, string ItemName, float ReductionPercent, IReadOnlyList<ShelterUnits> Units)
{
    /// <summary>How many units the Rest uses up.</summary>
    public int Quantity => Units.Sum(units => units.Quantity);

    /// <summary>Uses up the units: they leave the backpacks of the heroes that carry them.</summary>
    public void Consume()
    {
        foreach (var units in Units)
        {
            units.Carrier.Inventory.RemoveItem(units.ItemId, units.Level, units.Quantity);
        }
    }
}

/// <summary>
/// Which shelter a party rests under outside a Safe place (Ramiro, 2026-12-27). A shelter needs one unit per living hero or one for
/// the whole party, as its item says. When the units of a hero shelter have different levels, the lowest level used sets the
/// reduction. Shelters do not add up: the party rests under the one that reduces the encounter chance most.
/// </summary>
public static class RestShelters
{
    /// <summary>The best shelter the party carries, or null when it carries none that covers it.</summary>
    public static RestShelterPlan? Plan(Party party, ItemCatalog items)
    {
        var living = party.Members.Count(hero => hero.IsAlive);
        if (living == 0)
        {
            return null;
        }

        return items.All.Where(item => item.Shelter is not null)
            .Select(item => PlanWith(party, item, living))
            .OfType<RestShelterPlan>()
            .OrderByDescending(plan => plan.ReductionPercent)
            .ThenBy(plan => plan.Quantity)
            .FirstOrDefault();
    }

    /// <summary>The percentage a shelter takes off the encounter chance, read from the current item; zero when the item left the catalog.</summary>
    public static float ReductionOf(RestShelterCover cover, ItemCatalog items) =>
        items.TryGet(cover.ItemId, out var item) && item.Shelter is { } shelter ? shelter.ReductionAt(cover.Level) : 0;

    /// <summary>The factor the encounter chance is multiplied by under <paramref name="reductionPercent"/>.</summary>
    public static float ChanceMultiplier(float reductionPercent) => 1 - reductionPercent / 100;

    /// <summary>Takes the highest levels first, so the lowest level used is as high as the party's units allow.</summary>
    private static RestShelterPlan? PlanWith(Party party, ItemTemplate item, int livingHeroes)
    {
        var shelter = item.Shelter!;
        var needed = shelter.Coverage == ShelterCoverage.Party ? 1 : livingHeroes;
        var stacks = party.Members
            .SelectMany(hero => hero.Inventory.Items.Where(stack => stack.Id == item.Id).Select(stack => (Carrier: hero, Stack: stack)))
            .OrderByDescending(entry => entry.Stack.Level)
            .ToArray();
        if (stacks.Sum(entry => (long)entry.Stack.Quantity) < needed)
        {
            return null;
        }

        var units = new List<ShelterUnits>();
        var left = needed;
        foreach (var (carrier, stack) in stacks)
        {
            var taken = Math.Min(left, stack.Quantity);
            units.Add(new ShelterUnits(carrier, item.Id, stack.Level, taken));
            left -= taken;
            if (left == 0)
            {
                break;
            }
        }

        var lowestLevel = units.Min(entry => entry.Level);
        return new RestShelterPlan(new RestShelterCover(item.Id, lowestLevel), item.Name, shelter.ReductionAt(lowestLevel), units);
    }
}
