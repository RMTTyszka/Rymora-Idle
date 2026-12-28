using RymoraLandOfHeroes.Core.Tests.ObjectMothers;
using RymoraLandOfHeroes.Core.Party;

namespace RymoraLandOfHeroes.Core.Tests.Party;

public sealed class InventoryTests
{
    [Fact]
    public void A_renamed_material_remains_the_same_inventory_item_by_guid()
    {
        var id = Guid.NewGuid().ToString();
        var inventory = new Inventory();
        inventory.AddItem(new Item("Old name", 1, 2, 1, id));
        inventory.AddItem(new Item("New name", 1, 2, 2, id));

        var item = Assert.Single(inventory.Items);
        Assert.Equal(id, item.Id);
        Assert.Equal("New name", item.Name);
        Assert.Equal(3, inventory.GetQuantity(id, 1));
    }

    [Fact]
    public void A_stack_takes_the_weight_of_the_units_that_arrive()
    {
        var inventory = new Inventory();
        inventory.AddItem(new Item("Iron", 1, 2, 1, "iron"));

        inventory.AddItem(new Item("Iron", 1, 3, 2, "iron"));

        Assert.Equal(9, inventory.TotalWeight);
    }

    [Fact]
    public void AddItem_groups_items_by_name_and_level()
    {
        var scenario = InventoryObjectMother.AddItemWithSameNameAndLevel();

        scenario.InputInventory.AddItem(scenario.InputItem);

        Assert.Equal(scenario.ExpectedQuantity, scenario.InputInventory.GetQuantity(scenario.AssertItemName, scenario.AssertItemLevel));
    }

    [Fact]
    public void AddItem_keeps_different_levels_separate()
    {
        var scenario = InventoryObjectMother.AddItemWithDifferentLevel();

        scenario.InputInventory.AddItem(scenario.InputItem);

        Assert.Equal(scenario.ExpectedQuantity, scenario.InputInventory.GetQuantity(scenario.AssertItemName, scenario.AssertItemLevel));
    }

    [Fact]
    public void TotalWeight_uses_item_weight_times_quantity()
    {
        var scenario = InventoryObjectMother.InventoryWithWeightedItems();

        var totalWeight = scenario.InputInventory.TotalWeight;

        Assert.Equal(scenario.ExpectedTotalWeight, totalWeight);
    }

    [Fact]
    public void RemoveItem_removes_requested_quantity()
    {
        var scenario = InventoryObjectMother.InventoryWithEnoughItemsToRemove();

        scenario.InputInventory.RemoveItem(scenario.InputItemName, scenario.InputItemLevel, scenario.InputQuantity);

        Assert.Equal(scenario.ExpectedRemainingQuantity, scenario.InputInventory.GetQuantity(scenario.InputItemName, scenario.InputItemLevel));
    }

    [Fact]
    public void RemoveItem_returns_false_when_quantity_is_insufficient()
    {
        var scenario = InventoryObjectMother.InventoryWithoutEnoughItemsToRemove();

        var result = scenario.InputInventory.RemoveItem(scenario.InputItemName, scenario.InputItemLevel, scenario.InputQuantity);

        Assert.Equal(scenario.ExpectedResult, result);
    }
}
