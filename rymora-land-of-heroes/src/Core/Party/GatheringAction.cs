using RymoraLandOfHeroes.Core.Automation;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.World;

namespace RymoraLandOfHeroes.Core.Party;

/// <summary>
/// A map action that collects one unit of material per passed skill test: the skill it tests, the kind of material it
/// collects, the terrain that allows it and the macro action that repeats it. <see cref="Verb"/> names it in logs.
/// </summary>
public sealed record GatheringAction(PartyActionType ActionType, MacroActionKind MacroKind, SkillType Skill, MaterialKind MaterialKind,
    string Verb)
{
    public static GatheringAction Mining { get; } =
        new(PartyActionType.Mine, MacroActionKind.Mine, SkillType.Mining, MaterialKind.Ore, "mine");
    public static GatheringAction Woodcutting { get; } =
        new(PartyActionType.CutWood, MacroActionKind.CutWood, SkillType.Lumberjacking, MaterialKind.Wood, "cut wood");
    public static GatheringAction Hunting { get; } =
        new(PartyActionType.Hunt, MacroActionKind.Hunt, SkillType.Skinning, MaterialKind.RawLeather, "hunt");

    public static GatheringAction Fishing { get; } =
        new(PartyActionType.Fish, MacroActionKind.Fish, SkillType.Fishing, MaterialKind.Fish, "fish");

    public static GatheringAction HerbGathering { get; } =
        new(PartyActionType.GatherHerbs, MacroActionKind.GatherHerbs, SkillType.Gathering, MaterialKind.Herb, "gather herbs");
    public static GatheringAction Prospecting { get; } =
        new(PartyActionType.Prospect, MacroActionKind.Prospect, SkillType.Prospecting, MaterialKind.Gem, "prospect");

    public static IReadOnlyList<GatheringAction> All { get; } = [Mining, Woodcutting, Hunting, Fishing, HerbGathering, Prospecting];

    public static bool IsGathering(PartyActionType action) => All.Any(gathering => gathering.ActionType == action);

    public static bool IsGathering(MacroActionKind kind) => All.Any(gathering => gathering.MacroKind == kind);

    public static GatheringAction For(PartyActionType action) => All.FirstOrDefault(gathering => gathering.ActionType == action)
        ?? throw new ArgumentOutOfRangeException(nameof(action), action, "Action does not gather materials.");

    public static GatheringAction For(MacroActionKind kind) => All.FirstOrDefault(gathering => gathering.MacroKind == kind)
        ?? throw new ArgumentOutOfRangeException(nameof(kind), kind, "Macro action does not gather materials.");

    public bool IsAllowedOn(TerrainData terrain) => ActionType switch
    {
        PartyActionType.Mine => terrain.AllowsMining,
        PartyActionType.CutWood => terrain.AllowsWoodcutting,
        PartyActionType.Hunt => terrain.AllowsHunting,
        PartyActionType.Fish => terrain.AllowsFishing,
        PartyActionType.GatherHerbs => true,
        PartyActionType.Prospect => terrain.AllowsProspecting,
        _ => false
    };
}
