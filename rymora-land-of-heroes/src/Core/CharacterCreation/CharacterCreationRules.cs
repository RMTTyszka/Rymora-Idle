using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.Core.CharacterCreation;

public sealed class CharacterCreationRules(CharacterCreationConfig config, ProgressionConfig progression, HeroFactory heroFactory)
{
    public int HeroCount => config.HeroCount;
    public int NameMaxLength => config.NameMaxLength;

    public HeroDraft CreateDraft() => new(
        new PointAllocation<AttributeType>(config.AttributePointsToDistribute, config.MaxDistributedPointsPerAttribute(progression)),
        new PointAllocation<SkillType>(config.SkillPointsToDistribute, config.MaxDistributedPointsPerSkill(progression)));

    /// <summary>
    /// What stops <paramref name="draft"/> from starting the game. Names are compared without surrounding whitespace and
    /// ignoring case, and must differ from every other draft of <paramref name="party"/>.
    /// </summary>
    public IReadOnlyList<HeroDraftIssue> Validate(HeroDraft draft, IReadOnlyList<HeroDraft> party)
    {
        var issues = new List<HeroDraftIssue>();
        AddNameIssues(draft, party, issues);
        if (draft.Race is null)
        {
            issues.Add(HeroDraftIssue.RaceMissing);
        }
        else if (!draft.Race.IsHeroRace)
        {
            issues.Add(HeroDraftIssue.RaceNotForHeroes);
        }

        if (draft.Weapon is null)
        {
            issues.Add(HeroDraftIssue.WeaponMissing);
        }
        else if (!Equipment.CanEquip(EquipmentSlot.MainHand, draft.Weapon))
        {
            issues.Add(HeroDraftIssue.WeaponNotForMainHand);
        }

        if (!draft.Attributes.IsComplete)
        {
            issues.Add(HeroDraftIssue.AttributePointsUnspent);
        }

        if (draft.Race is { IsHeroRace: true }
            && heroFactory.CreateAttributes(draft.Race, draft.Attributes).All.Values.Any(stat => stat.Points <= 0))
        {
            issues.Add(HeroDraftIssue.AttributeAtZero);
        }

        if (!draft.Skills.IsComplete)
        {
            issues.Add(HeroDraftIssue.SkillPointsUnspent);
        }

        return issues;
    }

    /// <summary>Whether the game can start: the party has the required number of heroes and every one is valid.</summary>
    public bool CanStart(IReadOnlyList<HeroDraft> party) =>
        party.Count == config.HeroCount && party.All(draft => Validate(draft, party).Count == 0);

    private void AddNameIssues(HeroDraft draft, IReadOnlyList<HeroDraft> party, List<HeroDraftIssue> issues)
    {
        var name = draft.TrimmedName;
        if (name.Length == 0)
        {
            issues.Add(HeroDraftIssue.NameMissing);
            return;
        }

        if (name.Length > config.NameMaxLength)
        {
            issues.Add(HeroDraftIssue.NameTooLong);
        }

        if (party.Any(other => !ReferenceEquals(other, draft)
                && string.Equals(other.TrimmedName, name, StringComparison.OrdinalIgnoreCase)))
        {
            issues.Add(HeroDraftIssue.NameTaken);
        }
    }
}
