namespace RymoraLandOfHeroes.Core.Loot;

/// <summary>What each kind of monster can drop, looked up by the id of its template.</summary>
public interface IMonsterDrops
{
    IReadOnlyList<ItemDrop> DropsOf(string monsterTemplateId);
}

public sealed class NoMonsterDrops : IMonsterDrops
{
    public static NoMonsterDrops Instance { get; } = new();

    public IReadOnlyList<ItemDrop> DropsOf(string monsterTemplateId) => [];
}
