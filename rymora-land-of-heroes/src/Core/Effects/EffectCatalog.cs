namespace RymoraLandOfHeroes.Core.Effects;

public sealed class EffectCatalog
{
    public static EffectCatalog Empty { get; } = new([]);

    private readonly Dictionary<string, EffectDefinition> _effects = new(StringComparer.OrdinalIgnoreCase);

    public EffectCatalog(IEnumerable<EffectDefinition> definitions)
    {
        ArgumentNullException.ThrowIfNull(definitions);
        foreach (var definition in definitions)
        {
            if (definition is null || !definition.IsValid())
            {
                throw new ArgumentException($"Effect {definition?.Id} has invalid data.", nameof(definitions));
            }

            if (!_effects.TryAdd(definition.Id, definition))
            {
                throw new ArgumentException($"Duplicate effect id: {definition.Id}.", nameof(definitions));
            }
        }
    }

    public IReadOnlyCollection<EffectDefinition> All => _effects.Values;

    public bool Contains(string id) => _effects.ContainsKey(id);

    public EffectDefinition? Find(string id) => _effects.GetValueOrDefault(id);

    public EffectDefinition Get(string id) =>
        Find(id) ?? throw new InvalidOperationException($"Effect {id} does not exist.");
}
