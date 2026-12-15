using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Effects;
using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.GodotAdapter.Content;

/// <summary>An effect as a race or creature record stores it: a pick from the effect catalog, or one written inline.</summary>
internal sealed class EffectSourceDto
{
    /// <summary>The id of an effect of the catalog. When it is set the effect is the catalog's and the fields below are ignored.</summary>
    public string? EffectId { get; set; }

    public string? Name { get; set; }
    public float? MinimumDuration { get; set; }
    public List<EffectPart>? Parts { get; set; }
}

/// <summary>A damage reaction as a race or creature record stores it.</summary>
internal sealed class DamageReactionDto
{
    public string Kind { get; set; } = string.Empty;
    public DamageType DamageType { get; set; }
    public float Percent { get; set; }
    public EffectSourceDto? Effect { get; set; }
}

/// <summary>Turns the innate effects and damage reactions written in a race or creature record into <see cref="CreatureTraits"/>.</summary>
internal static class CreatureTraitsLoader
{
    private const string DamageTakenKind = "DamageTaken";
    private const string ApplyEffectKind = "ApplyEffect";

    public static CreatureTraits Load(string ownerId, string ownerName, IReadOnlyList<EffectSourceDto>? innateEffects,
        IReadOnlyList<DamageReactionDto>? damageReactions, EffectCatalog catalog)
    {
        var innate = (innateEffects ?? []).Select((source, index) =>
            Resolve(source, $"inline:{ownerId}:innate:{index}", EffectDefinition.UnusedMinimumDuration, ownerName, catalog)).ToArray();
        var reactions = (damageReactions ?? []).Select((reaction, index) =>
            ReadReaction(reaction, $"inline:{ownerId}:reaction:{index}", ownerName, catalog)).ToArray();
        return new CreatureTraits { InnateEffects = innate, DamageReactions = reactions };
    }

    private static DamageReaction ReadReaction(DamageReactionDto reaction, string inlineId, string ownerName, EffectCatalog catalog) =>
        reaction.Kind switch
        {
            DamageTakenKind => new DamageTakenReaction(reaction.DamageType, reaction.Percent),
            ApplyEffectKind => new ApplyEffectReaction(reaction.DamageType, Resolve(
                reaction.Effect ?? throw new InvalidOperationException($"{ownerName} has a damage reaction that applies no effect."),
                inlineId, defaultDuration: null, ownerName, catalog)),
            _ => throw new InvalidOperationException($"{ownerName} has an unknown damage reaction kind: {reaction.Kind}.")
        };

    private static EffectDefinition Resolve(EffectSourceDto source, string inlineId, float? defaultDuration, string ownerName,
        EffectCatalog catalog)
    {
        if (!string.IsNullOrWhiteSpace(source.EffectId))
        {
            return catalog.Find(source.EffectId)
                ?? throw new InvalidOperationException($"{ownerName} uses an effect that does not exist: {source.EffectId}.");
        }

        var definition = new EffectDefinition(inlineId, source.Name ?? string.Empty,
            source.MinimumDuration ?? defaultDuration ?? 0, source.Parts?.ToArray() ?? []);
        return definition.IsValid()
            ? definition
            : throw new InvalidOperationException($"{ownerName} has an invalid inline effect: {source.Name}.");
    }
}
