namespace RymoraLandOfHeroes.Core.Content;

public interface IWeaponCatalog
{
    WeaponTemplate GetWeapon(string name);
    IReadOnlyList<WeaponTemplate> GetAllWeapons();
}

public interface IMaterialCatalog
{
    MaterialItem GetMaterial(string name);
    IReadOnlyList<MaterialItem> GetAllMaterials();
}
