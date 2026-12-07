using System.Text.Json.Serialization;
using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.Core.Combat;

[JsonConverter(typeof(JsonStringEnumConverter<PowerStatKind>))]
public enum PowerStatKind
{
    Attribute,
    Skill,
    Property
}

public sealed record PowerStatTerm(PowerStatKind Kind, string Stat, float Multiplier);

public sealed record PowerLifeScaling(float NeutralPercent, float Coefficient);

public sealed record PowerDefinition(
    string Id,
    string Name,
    CombatPower Behavior,
    float CastingTime,
    int Minimum,
    int Maximum,
    IReadOnlyList<PowerStatTerm> Terms,
    bool DivideByTargetLife = false,
    PowerLifeScaling? LifeScaling = null,
    bool IsDefault = false);

public sealed class PowerCatalog
{
    private readonly Dictionary<string, PowerDefinition> _powers = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<CombatPower, string> _defaults = new();

    public PowerCatalog(IEnumerable<PowerDefinition> definitions)
    {
        ArgumentNullException.ThrowIfNull(definitions);
        foreach (var definition in definitions)
        {
            Validate(definition);
            var snapshot = definition with { Terms = Array.AsReadOnly(definition.Terms.ToArray()) };
            if (!_powers.TryAdd(snapshot.Id, snapshot))
            {
                throw new ArgumentException($"Duplicate power id: {snapshot.Id}.", nameof(definitions));
            }
            if (snapshot.IsDefault && !_defaults.TryAdd(snapshot.Behavior, snapshot.Id))
                throw new ArgumentException($"Multiple default powers for {snapshot.Behavior}.", nameof(definitions));
        }
    }

    public IReadOnlyCollection<PowerDefinition> All => _powers.Values;

    public bool Contains(string id) => _powers.ContainsKey(id);

    public PowerDefinition? Find(string id) => _powers.GetValueOrDefault(id);

    public PowerDefinition Get(CombatPower behavior, string? id = null)
    {
        var key = id ?? _defaults.GetValueOrDefault(behavior, behavior.ToString());
        if (!_powers.TryGetValue(key, out var definition) || definition.Behavior != behavior)
        {
            throw new InvalidOperationException($"Power {key} is missing or has an incompatible effect.");
        }
        return definition;
    }

    public static void Validate(PowerDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (string.IsNullOrWhiteSpace(definition.Id) || string.IsNullOrWhiteSpace(definition.Name)
            || !Enum.IsDefined(definition.Behavior) || !float.IsFinite(definition.CastingTime) || definition.CastingTime <= 0
            || definition.Minimum < 0 || definition.Maximum < definition.Minimum || definition.Terms is null)
        {
            throw new ArgumentException($"Power {definition.Id} has invalid data.", nameof(definition));
        }
        if (definition.LifeScaling is { } scaling
            && (!float.IsFinite(scaling.NeutralPercent) || scaling.NeutralPercent is < 0 or > 100
                || !float.IsFinite(scaling.Coefficient)))
        {
            throw new ArgumentException($"Power {definition.Id} has invalid target life scaling.", nameof(definition));
        }
        foreach (var term in definition.Terms)
        {
            var validStat = term is not null && float.IsFinite(term.Multiplier) && term.Kind switch
            {
                PowerStatKind.Attribute => Enum.TryParse<AttributeType>(term.Stat, true, out var attribute) && Enum.IsDefined(attribute),
                PowerStatKind.Skill => Enum.TryParse<SkillType>(term.Stat, true, out var skill) && Enum.IsDefined(skill),
                PowerStatKind.Property => Enum.TryParse<PropertyType>(term.Stat, true, out var property) && Enum.IsDefined(property),
                _ => false
            };
            if (!validStat)
            {
                throw new ArgumentException($"Power {definition.Id} has an invalid stat contribution.", nameof(definition));
            }
        }
    }

    public static PowerCatalog Default { get; } = new([
        new("Heal", "Heal", CombatPower.Heal, 6, 5, 15,
        [
            new(PowerStatKind.Attribute, "Wisdom", 2),
            new(PowerStatKind.Skill, "Healing", 2),
            new(PowerStatKind.Skill, "Magery", 2)
        ]),
        new("GoblinPunch", "Goblin Punch", CombatPower.GoblinPunch, 6, 7, 22,
        [
            new(PowerStatKind.Attribute, "Strength", 1),
            new(PowerStatKind.Skill, "Wrestling", 1),
            new(PowerStatKind.Attribute, "Vitality", 1),
            new(PowerStatKind.Property, "PowerDamage", 1)
        ], LifeScaling: new(50, 1))
    ]);
}
