using RymoraLandOfHeroes.Core.Party;

namespace RymoraLandOfHeroes.Core.Automation;

/// <summary>One run of a macro action: the <paramref name="Step"/> the party has to do now.</summary>
public sealed record MacroActionExecution(string ExecutionId, MacroAction Action, PartyPlanStep Step);
