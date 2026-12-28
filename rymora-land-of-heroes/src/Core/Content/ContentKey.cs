namespace RymoraLandOfHeroes.Core.Content;

/// <summary>What identifies a content record, such as a material or a piece of equipment: its id, or its name when it has none.</summary>
public static class ContentKey
{
    public static string Of(string? id, string name) => string.IsNullOrWhiteSpace(id) ? name : id;

    public static string Of(MaterialItem material) => Of(material.Id, material.Name);

    public static string Of(IEquipmentTemplate equipment) => Of(equipment.Id, equipment.Name);
}
