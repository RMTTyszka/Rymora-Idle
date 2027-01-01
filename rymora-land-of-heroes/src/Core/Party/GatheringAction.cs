using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.World;
using Kind = RymoraLandOfHeroes.Core.Content.MaterialKind;

namespace RymoraLandOfHeroes.Core.Party;

/// <summary>
/// A map action that collects one unit of material per passed skill test: the skill it tests, the kind of material it
/// collects (none when it gives several kinds) and the terrain that allows it. <see cref="Verb"/> names it in logs.
/// </summary>
public sealed record GatheringAction(PartyActionType ActionType, SkillType Skill, Kind? MaterialKind,
    string Verb)
{
    public static GatheringAction Mining { get; } =
        new(PartyActionType.Mine, SkillType.Mining, Kind.Ore, "mine");
    public static GatheringAction Woodcutting { get; } =
        new(PartyActionType.CutWood, SkillType.Lumberjacking, Kind.Wood, "cut wood");
    public static GatheringAction Hunting { get; } =
        new(PartyActionType.Hunt, SkillType.Skinning, Kind.RawLeather, "hunt");

    public static GatheringAction Fishing { get; } =
        new(PartyActionType.Fish, SkillType.Fishing, Kind.Fish, "fish");

    public static GatheringAction HerbGathering { get; } =
        new(PartyActionType.GatherHerbs, SkillType.Gathering, Kind.Herb, "gather herbs");
    public static GatheringAction Prospecting { get; } =
        new(PartyActionType.Prospect, SkillType.Prospecting, Kind.Gem, "prospect");


    /// <summary>Collecting what the kept animals of a house with a stable made: it gives whatever materials they make, so it has no one kind.</summary>
    public static GatheringAction Stable { get; } =
        new(PartyActionType.TendStable, SkillType.AnimalTaming, null, "collect from the stable");

    public static IReadOnlyList<GatheringAction> All { get; } = [Mining, Woodcutting, Hunting, Fishing, HerbGathering, Prospecting, Stable];

    public static bool IsGathering(PartyActionType action) => All.Any(gathering => gathering.ActionType == action);

    public static GatheringAction For(PartyActionType action) => All.FirstOrDefault(gathering => gathering.ActionType == action)
        ?? throw new ArgumentOutOfRangeException(nameof(action), action, "Action does not gather materials.");

    public bool IsAllowedOn(TerrainData terrain) => ActionType switch
    {
        PartyActionType.Mine => terrain.AllowsMining,
        PartyActionType.CutWood => terrain.AllowsWoodcutting,
        PartyActionType.Hunt => terrain.AllowsHunting,
        PartyActionType.Fish => terrain.AllowsFishing,
        PartyActionType.GatherHerbs => true,
        PartyActionType.Prospect => terrain.AllowsProspecting,
        PartyActionType.TendStable => true,
        _ => false
    };
}
