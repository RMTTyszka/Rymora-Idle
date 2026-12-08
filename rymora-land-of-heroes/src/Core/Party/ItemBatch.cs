namespace RymoraLandOfHeroes.Core.Party;

/// <summary>Units of a stack that entered a backpack at the same moment, in seconds of play time.</summary>
public readonly record struct ItemBatch(int Quantity, double AcquiredAtSeconds);
