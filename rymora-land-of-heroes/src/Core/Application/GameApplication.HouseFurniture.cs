using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Effects;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Housing;
using RymoraLandOfHeroes.Core.Party;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Application;

/// <summary>
/// Furniture in the house (Ramiro, 2027-01-01): items of the catalog that carry a furniture bonus (Items editor, "Furniture"),
/// made at the sawmill and placed in the house, as many as the type allows. Heroes who rest in the house get the bonuses of
/// its furniture for the furniture's time, or until they rest again, whichever comes first.
/// </summary>
public sealed partial class GameApplication
{
    /// <summary>The destination a Deposit step names for placing furniture.</summary>
    public const string FurnitureDestination = "furniture";

    private static bool IsFurnitureDeposit(PartyPlanStep deposit) =>
        string.Equals(deposit.TargetId, FurnitureDestination, StringComparison.OrdinalIgnoreCase);

    /// <summary>How many pieces the finished house holds.</summary>
    public int FurnitureSlots => BuiltHouseType?.FurnitureSlots ?? 0;

    /// <summary>The catalog item <paramref name="stack"/> is when it is furniture, or null when it is not.</summary>
    public ItemTemplate? GetFurniture(Item stack) =>
        !string.IsNullOrWhiteSpace(stack.Id) && _items.TryGet(stack.Id, out var template) && template.Furniture is not null ? template : null;

    /// <summary>The pieces placed in the house, with the bonus each gives, for what the house screen shows.</summary>
    public IReadOnlyList<(Item Piece, ItemTemplate Template)> GetPlacedFurniture() => (House?.Furniture.Items ?? [])
        .Select(piece => (Piece: piece, Template: GetFurniture(piece)))
        .Where(entry => entry.Template is not null)
        .Select(entry => (entry.Piece, entry.Template!))
        .ToArray();

    private int PlacedFurnitureCount => House?.Furniture.Items.Sum(piece => piece.Quantity) ?? 0;

    private string? PlaceFurniture(GameParty party, PlayerHouse house, Creature giver, Item item, int units)
    {
        if (!house.IsBuilt)
        {
            return NoStorageRefusal;
        }

        if (GetFurniture(item) is null)
        {
            return $"{item.Name} is not furniture.";
        }

        var placed = Math.Min(units, FurnitureSlots - PlacedFurnitureCount);
        if (placed <= 0)
        {
            return $"The {BuiltHouseType!.Name} has no room for more furniture.";
        }

        var taken = giver.Inventory.TakeItem(item.Key, item.Level, placed)!;
        house.Furniture.AddItem(item.WithQuantity(placed), taken);
        RecordItem(party, ActivityEventKind.FurniturePlaced, item, placed, HeroOf(party, giver));
        return null;
    }

    /// <summary>Hands pieces from the house's furniture to a hero or mount of the party at the house.</summary>
    public bool TakeFurniture(string partyId, Creature receiver, string itemKey, int itemLevel, int quantity) =>
        TakeFromHouse(partyId, receiver, house => house.Furniture, ActivityEventKind.FurnitureTaken, itemKey, itemLevel, quantity);

    /// <summary>
    /// A Rest starts: the bonuses of the furniture a creature got from its last Rest end, and a Rest in the house gives the bonuses of
    /// the furniture placed there, each for its time. The same effect from several pieces lasts as long as the longest of them.
    /// </summary>
    private void RenewFurnitureBonuses(GameParty party)
    {
        var bonuses = World.IsHouseAt(party.Position)
            ? GetPlacedFurniture().Select(entry => entry.Template.Furniture!)
                .GroupBy(bonus => bonus.EffectId, StringComparer.OrdinalIgnoreCase)
                .Select(group => group.MaxBy(bonus => bonus.DurationSeconds)!)
                .Where(bonus => Effects.Contains(bonus.EffectId))
                .ToArray()
            : [];
        foreach (var creature in party.Fighters.Where(creature => creature.IsAlive))
        {
            creature.LastingEffects.RemoveBonus(BonusType.Furniture);
            foreach (var bonus in bonuses)
            {
                creature.CarryFurnitureEffect(Effects.Get(bonus.EffectId), bonus);
            }

            FollowLastingEffects(creature, party);
        }
    }
}
