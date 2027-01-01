using System.Collections.Frozen;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Configuration;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Effects;
using RymoraLandOfHeroes.Core.Party;

namespace RymoraLandOfHeroes.Core.Hero;

public sealed class Creature
{
    /// <summary>A Vitality penalty can take the maximum life down to this and no further, so it never kills by itself.</summary>
    private const float MinimumPenalizedMaxLife = 1;
    private const int ResurrectionPoints = 1;
    private readonly HashSet<string> _knownPlaceIds = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> _gossipProgress = new(StringComparer.OrdinalIgnoreCase);
    private readonly SpiritPointsConfig _spiritPointsConfig;
    private readonly ItemLevelBonusRules _itemBonuses;
    private readonly LifeConfig _lifeConfig;
    private readonly CreatureLevelConfig _levelConfig;
    private float _vitalityEffectPoints;
    private float _intuitionEffectPoints;
    private float _life;
    private int _spiritPoints;

    public Creature(
        string name,
        StatBlock<AttributeType> attributes,
        StatBlock<SkillType> skills,
        StatBlock<PropertyType> properties,
        Equipment equipment,
        LifeConfig lifeConfig,
        string? archetypeId = null,
        SpiritPointsConfig? spiritPointsConfig = null,
        ItemLevelBonusRules? itemBonuses = null,
        IReadOnlyDictionary<PropertyType, float>? innateBonuses = null,
        CreatureTraits? traits = null,
        Race? race = null,
        string? templateId = null,
        MonsterRankProfile? rank = null,
        CreatureLevelConfig? levelConfig = null,
        OwnStatBonuses? ownStatBonuses = null)
        : this(name, attributes, skills, properties, equipment, lifeConfig, life: null, id: null,
            archetypeId: archetypeId, spiritPoints: null, spiritRecoverySeconds: 0, lifeRecoverySeconds: 0,
            spiritPointsConfig: spiritPointsConfig ?? SpiritPointsConfig.Default,
            itemBonuses: itemBonuses ?? ItemLevelBonusRules.Default, innateBonuses, traits, race, templateId, rank ?? MonsterRankProfile.Normal,
            levelConfig ?? CreatureLevelConfig.Default, ownStatBonuses ?? OwnStatBonuses.None)
    {
    }

    private Creature(
        string name,
        StatBlock<AttributeType> attributes,
        StatBlock<SkillType> skills,
        StatBlock<PropertyType> properties,
        Equipment equipment,
        LifeConfig lifeConfig,
        float? life,
        string? id,
        string? archetypeId,
        int? spiritPoints,
        double spiritRecoverySeconds,
        double lifeRecoverySeconds,
        SpiritPointsConfig spiritPointsConfig,
        ItemLevelBonusRules itemBonuses,
        IReadOnlyDictionary<PropertyType, float>? innateBonuses,
        CreatureTraits? traits,
        Race? race,
        string? templateId,
        MonsterRankProfile rank,
        CreatureLevelConfig levelConfig,
        OwnStatBonuses ownStatBonuses)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        Id = id ?? Guid.NewGuid().ToString("N");
        Name = name;
        _levelConfig = levelConfig;
        ArchetypeId = archetypeId;
        Attributes = attributes;
        Skills = skills;
        OwnStatBonuses = ownStatBonuses;
        FollowRaceAndKind(race);
        Properties = properties;
        Equipment = equipment;
        _lifeConfig = lifeConfig;
        TemplateId = templateId;
        Rank = rank;

        Life = life ?? MaxLife;
        _spiritPointsConfig = spiritPointsConfig;
        _itemBonuses = itemBonuses;
        Race = race;
        OwnInnateBonuses = innateBonuses?.ToFrozenDictionary() ?? FrozenDictionary<PropertyType, float>.Empty;
        OwnTraits = traits ?? CreatureTraits.None;
        InnateBonuses = race is null ? OwnInnateBonuses : StatBonuses.Sum(race.PropertyBonuses, OwnInnateBonuses);
        Traits = CreatureTraits.Combine(race?.Traits, OwnTraits);
        _spiritPoints = spiritPoints ?? MaxSpiritPoints;
        SpiritRecoverySeconds = spiritRecoverySeconds;
        LifeRecoverySeconds = lifeRecoverySeconds;
    }

    public static Creature Restore(
        string name,
        StatBlock<AttributeType> attributes,
        StatBlock<SkillType> skills,
        StatBlock<PropertyType> properties,
        Equipment equipment,
        float life,
        LifeConfig lifeConfig,
        string? id = null,
        string? archetypeId = null,
        int? spiritPoints = null,
        double spiritRecoverySeconds = 0,
        double lifeRecoverySeconds = 0,
        SpiritPointsConfig? spiritPointsConfig = null,
        ItemLevelBonusRules? itemBonuses = null,
        IReadOnlyDictionary<PropertyType, float>? innateBonuses = null,
        CreatureTraits? traits = null,
        Race? race = null,
        string? templateId = null,
        MonsterRankProfile? rank = null,
        CreatureLevelConfig? levelConfig = null,
        OwnStatBonuses? ownStatBonuses = null)
    {
        if (!float.IsFinite(life) || life < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(life), "Saved life cannot be negative.");
        }

        if (spiritPoints is < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(spiritPoints), "Saved Spirit Points cannot be negative.");
        }

        if (!IsValidRecoveryProgress(spiritRecoverySeconds))
        {
            throw new ArgumentOutOfRangeException(nameof(spiritRecoverySeconds));
        }

        if (!IsValidRecoveryProgress(lifeRecoverySeconds))
        {
            throw new ArgumentOutOfRangeException(nameof(lifeRecoverySeconds));
        }

        return new Creature(name, attributes, skills, properties, equipment, lifeConfig,
            life, id, archetypeId, spiritPoints, spiritRecoverySeconds,
            lifeRecoverySeconds, spiritPointsConfig ?? SpiritPointsConfig.Default, itemBonuses ?? ItemLevelBonusRules.Default, innateBonuses, traits, race,
            templateId, rank ?? MonsterRankProfile.Normal, levelConfig ?? CreatureLevelConfig.Default, ownStatBonuses ?? OwnStatBonuses.None);
    }

    /// <summary>
    /// Every creature reads, at every query, the attribute points of its race and the attribute and skill points of its own kind
    /// on top of the points it keeps, and no attribute reads below <see cref="AttributeLimits.MinimumPoints"/> (Ramiro, 2026-12-25).
    /// </summary>
    private void FollowRaceAndKind(Race? race)
    {
        foreach (var (attribute, stat) in Attributes.All)
        {
            stat.FollowBonus(() => (race?.AttributeBonuses.GetValueOrDefault(attribute) ?? 0) + OwnStatBonuses.Attributes.GetValueOrDefault(attribute));
            stat.Minimum = AttributeLimits.MinimumPoints;
        }

        foreach (var (skill, stat) in Skills.All)
        {
            stat.FollowBonus(() => OwnStatBonuses.Skills.GetValueOrDefault(skill));
        }
    }

    public string Id { get; }
    public string Name { get; }

    /// <summary>
    /// The level, worked out from the creature's own skill and attribute points at every query and never stored (see
    /// <see cref="CreatureLevelConfig"/>). The points include the race; equipment and effects do not count.
    /// </summary>
    public int Level => _levelConfig.LevelOf(Attributes, Skills);

    /// <summary>The archetype of the monster template this creature was made from. Heroes have none.</summary>
    public string? ArchetypeId { get; }
    /// <summary>
    /// The current life, never above the maximum: the stored life is only what was left after the damage, so a rule that
    /// lowers the maximum, or an effect that ends, lowers the life with it as soon as it is read.
    /// </summary>
    public float Life
    {
        get => Math.Min(_life, MaxLife);
        private set => _life = value;
    }

    /// <summary>The id of the content template the creature was made from, which its life rule and kind are read from.</summary>
    public string? TemplateId { get; }

    /// <summary>The rank of the monster template this creature was made from, read from the template again whenever a save is restored. Heroes are Normal.</summary>
    public MonsterRankProfile Rank { get; }

    /// <summary>
    /// The maximum life, including what the Vitality of the active effects adds to it for as long as they last, times the multiplier
    /// of the rank. It is a formula of the life rule and the Vitality points, worked out at every query and never stored.
    /// </summary>
    public float MaxLife => MaxLifeFor(BaseMaxLife, MaxLifeBonus) * Rank.LifeMultiplier;

    /// <summary>The maximum life without the effects: the base life plus what the creature's Vitality adds.</summary>
    public float BaseMaxLife => _lifeConfig.BaseLife + Attributes[AttributeType.Vitality].GetValue() * _lifeConfig.VitalityLifeMultiplier;

    /// <summary>What the Vitality of the active effects adds to the maximum life right now.</summary>
    public float MaxLifeBonus =>
        (Attributes[AttributeType.Vitality].ValueWith(_vitalityEffectPoints) - Attributes[AttributeType.Vitality].GetValue()) * _lifeConfig.VitalityLifeMultiplier;

    /// <summary>The current Spirit Points, never above the maximum, as <see cref="Life"/>.</summary>
    public int SpiritPoints => Math.Min(_spiritPoints, MaxSpiritPoints);

    /// <summary>The maximum Spirit Points, including what the Intuition of the active effects adds for as long as they last.</summary>
    public int MaxSpiritPoints => Math.Max(0, int.CreateSaturating(
        _spiritPointsConfig.BasePoints + _spiritPointsConfig.PointsPerIntuitionModifier * Math.Truncate(IntuitionWithEffects)
        + EquipmentBonus(PropertyType.SpiritPoints)));

    private float IntuitionWithEffects => Attributes[AttributeType.Intuition].ValueWith(_intuitionEffectPoints);

    internal double SpiritRecoverySeconds { get; private set; }
    internal double LifeRecoverySeconds { get; private set; }
    public StatBlock<AttributeType> Attributes { get; }
    public StatBlock<SkillType> Skills { get; }
    public StatBlock<PropertyType> Properties { get; }
    public Equipment Equipment { get; }

    /// <summary>
    /// The race of the creature, the one the content registry holds. A creature keeps only a reference to it (its id in a save)
    /// and reads from it whatever the race gives, so a change to the race reaches every creature of it.
    /// </summary>
    public Race? Race { get; }

    /// <summary>The property points the creature has of its own kind, apart from its race. They never scale with level.</summary>
    public IReadOnlyDictionary<PropertyType, float> OwnInnateBonuses { get; }

    /// <summary>The innate effects and damage reactions the creature has of its own kind, apart from its race.</summary>
    public CreatureTraits OwnTraits { get; }

    /// <summary>The attribute and skill points the creature has of its own kind, apart from its race, read on top of its own points.</summary>
    public OwnStatBonuses OwnStatBonuses { get; }

    /// <summary>The property points of its race plus its own. Derived from <see cref="Race"/>, never saved. They never scale with level.</summary>
    public IReadOnlyDictionary<PropertyType, float> InnateBonuses { get; }

    /// <summary>The innate effects and damage reactions of its race plus its own. Derived from <see cref="Race"/>, never saved.</summary>
    public CreatureTraits Traits { get; }

    /// <summary>What the race and the kind of the creature add to <paramref name="property"/>, as an innate bonus.</summary>
    public float InnateBonus(PropertyType property) => InnateBonuses.GetValueOrDefault(property);

    /// <summary>What the level of the equipped items (apart from the main hand and off hand) adds to <paramref name="property"/>, as an innate bonus.</summary>
    public float EquipmentBonus(PropertyType property) => _itemBonuses.PropertyBonus(Equipment, property);

    /// <summary>What the level of <paramref name="weapon"/> adds to <paramref name="property"/>, for the attacks made with it only.</summary>
    public float WeaponBonus(WeaponInstance weapon, PropertyType property) => _itemBonuses.WeaponBonus(weapon, property);

    /// <summary>What an attack speed point is worth and how many points each Agility level gives to every weapon cooldown.</summary>
    public AttackSpeedConfig AttackSpeed => _itemBonuses.AttackSpeed;

    /// <summary>What the off hand item adds to <paramref name="property"/> as its own stat: a catalyst's SpecialHit, read by the power test.</summary>
    public float OffhandBonus(PropertyType property) => _itemBonuses.OffhandPropertyBonus(Equipment, property);

    /// <summary>The levels the off hand item adds to <paramref name="skill"/> as its own stat: a shield's Parry, read by its defense.</summary>
    public float OffhandSkillLevels(SkillType skill) => _itemBonuses.OffhandSkillLevel(Equipment, skill);

    /// <summary>The points of Hit the worn shield takes from every attack its bearer makes.</summary>
    public float ShieldHitPenalty => Equipment.Shield?.Shield?.HitPenalty ?? 0;

    /// <summary>The bonuses the equipped items give, for showing.</summary>
    public IEnumerable<ItemBonus> BonusesOf(EquipmentSlot slot, IEquipmentInstance item) => _itemBonuses.BonusesOf(slot, item);

    /// <summary>The items this hero carries, apart from the equipment they wear.</summary>
    public Inventory Inventory { get; } = new();

    /// <summary>The effects the creature carries beyond combat, such as an elixir's.</summary>
    public LastingEffectSet LastingEffects { get; } = new();

    /// <summary>The powers the creature used that are still waiting before it can use them again.</summary>
    public PowerCooldowns PowerCooldowns { get; } = new();

    /// <summary>
    /// The creature carries the effect of an item it used for the effect's play time, in and out of combat. Returns the
    /// effects it took the place of: the same effect carried before, or the creature's former elixir.
    /// </summary>
    public IReadOnlyList<LastingEffect> CarryItemEffect(EffectDefinition effect, ConsumableEffect use) =>
        LastingEffects.Add(effect, use.DurationSeconds, use.Elixir);

    /// <summary>The creature carries the effect of the furniture it rested among, a Furniture bonus, for the furniture's play time.</summary>
    public IReadOnlyList<LastingEffect> CarryFurnitureEffect(EffectDefinition effect, FurnitureBonus furniture) =>
        LastingEffects.Add(effect, furniture.DurationSeconds, bonus: BonusType.Furniture);

    /// <summary>What an item the creature used restores at once: its life is a direct heal, which restrictions can stop.</summary>
    internal (float Life, int SpiritPoints) TakeRestoration(ItemRestoration restoration, IEffectRestrictions restrictions) =>
        (HealDirectly(restoration.Life, restrictions), RecoverSpiritPoints(restoration.SpiritPoints));

    public float CarriedWeight => Inventory.TotalWeight + Equipment.TotalWeight;
    public bool IsAlive => Life > 0;
    public double LifePercent => (double)Life * 100 / MaxLife;

    /// <summary>The animal this hero tamed and takes along, or null. Only a hero has one.</summary>
    public TamedAnimal? Companion { get; private set; }

    /// <summary>Takes <paramref name="animal"/> as the companion, in place of the one the hero had.</summary>
    public void SetCompanion(TamedAnimal? animal) => Companion = animal;

    /// <summary>
    /// The mount this hero tamed, or null. A hero has at most one. It never fights: it carries its own inventory and, while the
    /// party travels mounted, the hero.
    /// </summary>
    public Creature? Mount { get; private set; }

    /// <summary>Takes <paramref name="mount"/> as the mount, in place of the one the hero had.</summary>
    public void SetMount(Creature? mount) => Mount = mount;

    /// <summary>The sex of a tamed animal or mount, drawn when it was tamed; null for a hero or a monster, which have none.</summary>
    public Sex? Sex { get; private set; }

    public void AssignSex(Sex sex) => Sex = sex;

    /// <summary>Whether combat loot goes into the mount's inventory before the hero's own (Ramiro, 2026-12-28).</summary>
    public bool PrioritizesMountInventory { get; set; }

    public CombatKnowledge Knowledge { get; } = new();
    public IReadOnlyList<CombatStrategyRule> CombatStrategy { get; private set; } = [];
    internal IReadOnlyCollection<string> KnownPlaceIds => _knownPlaceIds;

    internal void LearnPlaces(IEnumerable<string> placeIds) => _knownPlaceIds.UnionWith(placeIds);
    internal bool KnowsPlace(string placeId) => _knownPlaceIds.Contains(placeId);

    /// <summary>How far the Gossip tests this creature knows of have filled each gossip, by gossip id (Ramiro, 2026-12-28).</summary>
    internal IReadOnlyDictionary<string, int> GossipProgress => _gossipProgress;

    internal int ProgressOnGossip(string gossipId) => _gossipProgress.GetValueOrDefault(gossipId);

    /// <summary>Takes <paramref name="progress"/> as the creature's progress on a gossip when it is more than what it knew.</summary>
    internal void RaiseGossipProgress(string gossipId, int progress)
    {
        if (progress > ProgressOnGossip(gossipId))
        {
            _gossipProgress[gossipId] = progress;
        }
    }

    public void SetCombatStrategy(IEnumerable<CombatStrategyRule> rules)
    {
        var strategy = rules.ToArray();
        if (strategy.Any(rule => rule is null || !rule.IsValid()))
        {
            throw new ArgumentException("Combat strategy contains an invalid rule.", nameof(rules));
        }

        CombatStrategy = Array.AsReadOnly(strategy);
    }

    /// <summary>
    /// Forgets a power. Every strategy rule that used it goes too, because a strategy is built only from what the
    /// creature knows. Returns whether the creature knew the power.
    /// </summary>
    public bool UnlearnPower(string powerId, PowerCatalog powers)
    {
        ArgumentNullException.ThrowIfNull(powers);
        if (!Knowledge.UnlearnPower(powerId))
        {
            return false;
        }

        CombatStrategy = Array.AsReadOnly(CombatStrategy.Where(rule => Knowledge.Allows(rule, powers)).ToArray());
        return true;
    }

    /// <summary>
    /// Turns a known passive power on. The creature keeps one active passive power per category, so the one it had
    /// in the same category is turned off. Returns false when the power is not known or is not passive.
    /// </summary>
    public bool ActivatePassive(string powerId, PowerCatalog powers)
    {
        ArgumentNullException.ThrowIfNull(powers);
        if (powers.Find(powerId) is not { IsPassive: true } power || !Knowledge.KnowsPower(power.Id))
        {
            return false;
        }

        foreach (var active in Knowledge.ActivePassiveIds.Where(id => powers.Find(id)?.PassiveCategory == power.PassiveCategory).ToArray())
        {
            Knowledge.DeactivatePassive(active);
        }

        return Knowledge.ActivatePassive(power.Id);
    }

    /// <summary>Turns a passive power off, leaving its category with no active power. Returns whether it was active.</summary>
    public bool DeactivatePassive(string powerId) => Knowledge.DeactivatePassive(powerId);

    private static float MaxLifeFor(float baseMaxLife, float bonus) => bonus < 0
        ? Math.Max(Math.Min(baseMaxLife, MinimumPenalizedMaxLife), baseMaxLife + bonus)
        : baseMaxLife + bonus;

    /// <summary>
    /// Makes the maximum life and Spirit Points count the attribute points <paramref name="modifier"/> says the effects acting on
    /// the creature add. The current life and Spirit Points do not change, unless they no longer fit under the new maximums.
    /// </summary>
    internal void FollowEffects(Func<AttributeType, float> modifier)
    {
        _vitalityEffectPoints = modifier(AttributeType.Vitality);
        _intuitionEffectPoints = modifier(AttributeType.Intuition);
        _life = Life;
        _spiritPoints = SpiritPoints;
    }

    public void TakeDamage(float amount)
    {
        if (amount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "Damage cannot be negative.");
        }

        Life = Math.Max(0, Life - amount);
    }

    public void Heal(float amount)
    {
        if (amount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "Heal cannot be negative.");
        }

        Life = Math.Min(MaxLife, Life + amount);
        if (Life >= MaxLife)
        {
            LifeRecoverySeconds = 0;
        }
    }

    /// <summary>
    /// Brings a fallen creature back with exactly 1 life and 1 Spirit Point (Ramiro, 2026-12-27), whatever it had when it fell.
    /// The one way a creature revives; both values stay under the creature's maximums.
    /// </summary>
    internal void Resurrect()
    {
        Life = Math.Min(ResurrectionPoints, MaxLife);
        _spiritPoints = Math.Min(ResurrectionPoints, MaxSpiritPoints);
    }

    internal bool TrySpendSpiritPoints(int cost)
    {
        var current = SpiritPoints;
        if (cost > current)
        {
            return false;
        }

        _spiritPoints = current - cost;
        return true;
    }

    internal int RecoverSpiritPoints(int amount)
    {
        var current = SpiritPoints;
        var recovered = Math.Min(amount, MaxSpiritPoints - current);
        _spiritPoints = current + recovered;
        if (_spiritPoints == MaxSpiritPoints)
        {
            SpiritRecoverySeconds = 0;
        }
        return recovered;
    }

    /// <summary>The property as the creature has it without active effects: its own points, its race and kind, and its equipment.</summary>
    public float PropertyWithoutEffects(PropertyType property) => Properties[property].GetValue() + InnateBonus(property) + EquipmentBonus(property);

    /// <summary>
    /// Advances the passive recovery outside combat, with the properties and restrictions of the effects the creature
    /// carries beyond combat.
    /// </summary>
    internal void AdvancePassiveRecovery(float deltaTime, RecoveryConfig recovery) =>
        AdvanceRecovery(deltaTime, recovery.Passive, recovery, PropertyOutOfCombat, LastingEffects);

    /// <summary>Advances the recovery at the pace of Rest, in place of the passive one, with the same speed and restrictions.</summary>
    internal void AdvanceRestRecovery(float deltaTime, RecoveryConfig recovery) =>
        AdvanceRecovery(deltaTime, recovery.Rest, recovery, PropertyOutOfCombat, LastingEffects);

    /// <summary>Healing over time outside combat, such as a heal over time effect the creature carries. Returns the life recovered.</summary>
    public float HealOverTime(float amount) => HealOverTime(amount, LastingEffects);

    /// <summary>A direct heal outside combat, such as what a potion restores at once. Returns the life recovered.</summary>
    public float HealDirectly(float amount) => HealDirectly(amount, LastingEffects);

    /// <summary>
    /// The one way life is healed at once: heal powers and what items restore. Nothing is healed while an effect acting on the
    /// creature stops direct heals, and never past the maximum life. Returns the life recovered.
    /// </summary>
    internal float HealDirectly(float amount, IEffectRestrictions restrictions) =>
        restrictions.BlocksDirectHeals ? 0 : HealFor(amount);

    /// <summary>
    /// The one way life is recovered over time: passive recovery, Rest and heal over time effects alike. Nothing is recovered
    /// while an effect acting on the creature takes healing over time away, and never past the maximum life. Returns the life
    /// recovered.
    /// </summary>
    internal float HealOverTime(float amount, IEffectRestrictions restrictions) =>
        restrictions.BlocksHealOverTime ? 0 : HealFor(amount);

    /// <summary>A heal weakened below zero heals nothing; it never takes life (Ramiro, 2026-12-28).</summary>
    private float HealFor(float amount)
    {
        var lifeBefore = Life;
        Heal(Math.Max(0, amount));
        return Life - lifeBefore;
    }

    /// <summary>The points of an attribute outside combat: the creature's own plus what the effects it carries beyond combat add.</summary>
    public float AttributePointsOutOfCombat(AttributeType attribute) => Attributes[attribute].PointsWith(LastingEffects.Modifier(attribute));

    /// <summary>The value of an attribute outside combat, from <see cref="AttributePointsOutOfCombat"/>.</summary>
    public float AttributeOutOfCombat(AttributeType attribute) => Attributes[attribute].ValueWith(LastingEffects.Modifier(attribute));

    /// <summary>A property outside combat: the value without combat effects plus what the effects it carries beyond combat add.</summary>
    public float PropertyOutOfCombat(PropertyType property) => PropertyWithoutEffects(property) + LastingEffects.Modifier(property);

    /// <summary>Passive recovery, read through <paramref name="propertyOf"/> and <paramref name="restrictions"/>, such as a fighter's in combat.</summary>
    internal void AdvancePassiveRecovery(float deltaTime, RecoveryConfig recovery, Func<PropertyType, float> propertyOf, IEffectRestrictions restrictions) =>
        AdvanceRecovery(deltaTime, recovery.Passive, recovery, propertyOf, restrictions);

    /// <summary>
    /// The one recovery of Spirit Points and life over time, at the pace of passive recovery or of Rest. LifeRegen and
    /// SpiritPointsRegen, read through <paramref name="propertyOf"/>, speed up their own cycle at either pace; the elapsed time of a
    /// cycle is kept in unspeeded seconds, so a change of speed or of pace keeps the progress. The life is healing over time, so the
    /// effects that take it away stop it; Spirit Points go on.
    /// </summary>
    private void AdvanceRecovery(float deltaTime, RecoveryPace pace, RecoveryConfig recovery, Func<PropertyType, float> propertyOf,
        IEffectRestrictions restrictions)
    {
        AdvanceSpiritRecovery(deltaTime * (1 + recovery.SpiritPointsRegen.BonusOf(propertyOf(PropertyType.SpiritPointsRegen))), pace.Spirit);
        if (!restrictions.BlocksHealOverTime)
        {
            AdvanceLifeRecovery(deltaTime * (1 + recovery.LifeRegen.BonusOf(propertyOf(PropertyType.LifeRegen))), pace.Life);
        }
    }

    private void AdvanceSpiritRecovery(float deltaTime, RecoveryCycle recovery)
    {
        if (!IsAlive || SpiritPoints >= MaxSpiritPoints)
        {
            return;
        }

        var (cycles, progress) = CountCycles(SpiritRecoverySeconds, deltaTime, recovery.IntervalSeconds);
        SpiritRecoverySeconds = progress;
        RecoverSpiritPoints(int.CreateSaturating((long)cycles * recovery.Points));
    }

    private void AdvanceLifeRecovery(float deltaTime, RecoveryCycle recovery)
    {
        if (!IsAlive || Life >= MaxLife)
        {
            LifeRecoverySeconds = 0;
            return;
        }

        var (cycles, progress) = CountCycles(LifeRecoverySeconds, deltaTime, recovery.IntervalSeconds);
        LifeRecoverySeconds = progress;
        if (cycles > 0)
        {
            Heal((float)Math.Min((double)cycles * recovery.Points, MaxLife));
        }
    }

    internal static bool IsValidRecoveryProgress(double seconds) => double.IsFinite(seconds) && seconds >= 0;

    private static (int Cycles, double Progress) CountCycles(double progress, float deltaTime, float interval)
    {
        var tolerance = Math.Min(1, interval) * 0.000001;
        var elapsed = progress + deltaTime + tolerance;
        return (int.CreateSaturating(Math.Floor(elapsed / interval)), Math.Max(0, elapsed % interval - tolerance));
    }
}
