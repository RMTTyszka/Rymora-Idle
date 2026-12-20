using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Crafting;

namespace RymoraLandOfHeroes.Core.Tests.Crafting;

public sealed class EquipmentMaterialRuleTests
{
    private static readonly MaterialItem IronIngot = new("Iron", Level: 1, Weight: 7.5f, "iron", MaterialKind.Ingot);
    private static readonly MaterialItem OakTimber = new("Oak", Level: 1, Weight: 1, "timber:oak", MaterialKind.Timber);

    [Theory]
    [InlineData(WeaponSize.Light, 1, 3.75f)]
    [InlineData(WeaponSize.Medium, 2, 7.5f)]
    [InlineData(WeaponSize.Heavy, 3, 11.25f)]
    public void A_weapon_takes_material_by_its_size_and_weighs_half_of_it(WeaponSize size, int quantity, float weight)
    {
        var recipe = CraftingRecipe.Weapon("sword", "Sword", MaterialKind.Ingot, size);

        Assert.Equal(quantity, recipe.MaterialQuantity);
        Assert.Equal(weight, recipe.GetProductWeight(IronIngot));
    }

    [Fact]
    public void A_wooden_weapon_follows_the_same_rule()
    {
        var recipe = CraftingRecipe.Weapon("club", "Club", MaterialKind.Timber, WeaponSize.Medium);

        Assert.Equal(2, recipe.MaterialQuantity);
        Assert.Equal(1f, recipe.GetProductWeight(OakTimber));
    }

    [Theory]
    [InlineData(ArmorCategory.Light, 2, 7.5f)]
    [InlineData(ArmorCategory.Medium, 4, 15f)]
    [InlineData(ArmorCategory.Heavy, 6, 22.5f)]
    public void A_chest_armor_takes_twice_the_material_of_a_weapon_and_weighs_half_of_it(
        ArmorCategory category, int quantity, float weight)
    {
        var recipe = CraftingRecipe.Armor("plate", "Plate", MaterialKind.Ingot, category);

        Assert.Equal(quantity, recipe.MaterialQuantity);
        Assert.Equal(weight, recipe.GetProductWeight(IronIngot));
    }

    [Theory]
    [InlineData(ShieldSize.Light, 1, 0.5f)]
    [InlineData(ShieldSize.Medium, 2, 1f)]
    [InlineData(ShieldSize.Heavy, 3, 1.5f)]
    public void A_shield_takes_material_by_its_size_like_a_weapon_and_weighs_half_of_it(ShieldSize size, int quantity, float weight)
    {
        var recipe = CraftingRecipe.Shield("shield", "Shield", MaterialKind.Timber, size);

        Assert.Equal(quantity, recipe.MaterialQuantity);
        Assert.Equal(weight, recipe.GetProductWeight(OakTimber));
    }
}
