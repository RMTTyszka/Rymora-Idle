namespace RymoraLandOfHeroes.Core.Hero;

/// <summary>The skill or the attribute of an animal that its training works on.</summary>
public readonly record struct AnimalFocus
{
    private readonly SkillType? _skill;
    private readonly AttributeType? _attribute;

    private AnimalFocus(SkillType? skill, AttributeType? attribute)
    {
        _skill = skill;
        _attribute = attribute;
    }

    public static AnimalFocus Of(SkillType skill) => new(skill, null);

    public static AnimalFocus Of(AttributeType attribute) => new(null, attribute);

    /// <summary>Every skill and every attribute: the animal can be trained in any of them.</summary>
    public static IReadOnlyList<AnimalFocus> All { get; } =
    [
        .. Enum.GetValues<AttributeType>().Select(Of),
        .. Enum.GetValues<SkillType>().Select(Of)
    ];

    /// <summary>The name of the skill or attribute, which is also how a plan, a macro or a save keeps it.</summary>
    public string Id => _skill?.ToString() ?? _attribute?.ToString() ?? string.Empty;

    public bool IsAttribute => _attribute is not null;

    /// <summary>Reads the id kept by <see cref="Id"/>. Returns false when it names neither a skill nor an attribute.</summary>
    public static bool TryParse(string? id, out AnimalFocus focus)
    {
        focus = default;
        if (string.IsNullOrWhiteSpace(id) || int.TryParse(id, out _))
        {
            return false;
        }

        if (Enum.TryParse<SkillType>(id, ignoreCase: true, out var skill) && Enum.IsDefined(skill))
        {
            focus = Of(skill);
            return true;
        }

        if (Enum.TryParse<AttributeType>(id, ignoreCase: true, out var attribute) && Enum.IsDefined(attribute))
        {
            focus = Of(attribute);
            return true;
        }

        return false;
    }

    /// <summary>The stat of <paramref name="creature"/> this focus names.</summary>
    public StatInstance StatOf(Creature creature) => _skill is { } skill ? creature.Skills[skill] : creature.Attributes[_attribute!.Value];
}
