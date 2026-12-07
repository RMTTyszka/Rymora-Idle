namespace RymoraLandOfHeroes.Core.Content;

public sealed class MonsterRace
{
    public MonsterRace(string id, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Id = id;
        Name = name;
    }

    public string Id { get; }
    public string Name { get; }
}
