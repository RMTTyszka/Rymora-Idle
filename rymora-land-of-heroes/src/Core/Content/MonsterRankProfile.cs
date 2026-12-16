namespace RymoraLandOfHeroes.Core.Content;

/// <summary>The rank of a monster and the abilities it was marked with. Every number it gives is worked out from the slots, never stored.</summary>
public readonly record struct MonsterRankProfile(MonsterRank Rank = MonsterRank.Normal, MonsterRankAbilities Abilities = MonsterRankAbilities.None)
{
    public static MonsterRankProfile Normal => default;

    public int Slots => Rank.Slots();

    /// <summary>The maximum life of the monster is multiplied by this.</summary>
    public int LifeMultiplier => Slots;

    /// <summary>How many targets each weapon attack hits.</summary>
    public int AreaTargets => Has(MonsterRankAbilities.Area) ? Slots : 1;

    /// <summary>What the attack speed is multiplied by.</summary>
    public int AttackSpeedMultiplier => Has(MonsterRankAbilities.Fast) ? Slots : 1;

    /// <summary>How many main-hand weapons the monster has besides its own main hand.</summary>
    public int ExtraWeaponCount => Has(MonsterRankAbilities.ExtraWeapons) ? Slots - 1 : 0;

    public bool IsValid => Enum.IsDefined(Rank) && (Abilities == MonsterRankAbilities.None || Rank != MonsterRank.Normal)
        && (Abilities & ~(MonsterRankAbilities.Area | MonsterRankAbilities.Fast | MonsterRankAbilities.ExtraWeapons)) == 0;

    private bool Has(MonsterRankAbilities ability) => (Abilities & ability) != 0;
}
