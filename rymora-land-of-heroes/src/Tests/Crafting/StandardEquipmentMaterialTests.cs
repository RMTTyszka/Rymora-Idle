using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Crafting;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Tests.ObjectMothers;

namespace RymoraLandOfHeroes.Core.Tests.Crafting;

public sealed class StandardEquipmentMaterialTests
{
    private static readonly MaterialItem IronOre = new("Iron", Level: 1, Weight: 3, "iron-ore", MaterialKind.Ore);
    private static readonly WeaponTemplate LongSword = new("Espada longa", WeaponSize.Medium, WeaponDamageCategory.Cutting, Id: "long-sword");
    private static readonly WeaponTemplate Club = new("Porrete", WeaponSize.Light, WeaponDamageCategory.Smashing, Id: "club");

    private static readonly CraftingRecipe[] Recipes =
    [
        CraftingRecipe.Weapon(LongSword.Id, LongSword.Name, MaterialKind.Ingot, LongSword.Size),
        CraftingRecipe.Weapon(Club.Id, Club.Name, MaterialKind.Timber, Club.Size)
    ];

    private static StandardEquipmentMaterial Standard => new(IronOre, MaterialProcessingConfig.DefaultSmelting, Recipes);

    [Fact]
    public void Metal_equipment_is_made_of_ingots_of_the_standard_ore()
    {
        var material = Standard.For(LongSword);

        Assert.NotNull(material);
        Assert.Equal((IronOre.Name, MaterialKind.Ingot, 7.5f), (material.Name, material.Kind!.Value, material.Weight));
    }

    [Fact]
    public void Equipment_that_is_not_metal_has_no_standard_material()
    {
        Assert.Null(Standard.For(Club));
    }

    [Fact]
    public void The_standard_material_must_be_an_ore()
    {
        Assert.Throws<ArgumentException>(() => new StandardEquipmentMaterial(IronOre with { Kind = MaterialKind.Wood },
            MaterialProcessingConfig.DefaultSmelting, Recipes));
    }

    [Fact]
    public void A_monster_weapon_is_made_of_the_standard_material_at_the_monster_level()
    {
        var pool = new EquipmentPool(new Dictionary<EquipmentSlot, IReadOnlyList<IEquipmentTemplate>>
        {
            [EquipmentSlot.MainHand] = [LongSword]
        }, Standard.For);

        var weapon = pool.CreateEquipment(new SequenceRandomSource(), level: 7).MainHand!;

        Assert.Equal((7, "Iron", 7.5f), (weapon.Level, weapon.Material, weapon.Weight));
    }
}
