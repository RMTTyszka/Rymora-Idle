using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Effects;
using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

public partial class HeroCombatPresenter : PanelContainer
{
    internal event Action? Closed;

    private readonly List<(string Id, int HeroCount)> _partyOptions = new();
    private readonly Dictionary<string, ActivityHistoryEntry> _lastResults = new();
    private readonly Dictionary<string, CombatInstance> _latestCombats = new();
    private static readonly Color BeneficialEffectColor = new(0.35f, 0.80f, 0.40f);
    private static readonly Color HarmfulEffectColor = new(0.90f, 0.35f, 0.30f);
    private static readonly Color NeutralEffectColor = new(0.85f, 0.75f, 0.35f);

    private readonly List<CombatantRow> _combatantRows = new();

    private sealed record CombatantRow(
        Combatant Combatant, Label Label, ProgressBar Life, Label SpiritPoints, ProgressBar SpiritBar, ProgressBar MainHand, ProgressBar? Offhand,
        IReadOnlyList<ProgressBar> ExtraWeapons, CastingBar Casting, RichTextLabel Effects);

    private GameApplication _application = null!;
    private MonsterSheetPresenter _monsterSheet = null!;
    private Combatant? _inspected;
    private long _inspectedRevision = -1;
    private Func<TilePosition, string> _locationName = null!;
    private OptionButton _partyFilter = null!;
    private Label _location = null!;
    private Label _state = null!;
    private Control _lineup = null!;
    private HBoxContainer _heroes = null!;
    private HBoxContainer _enemies = null!;
    private Button _retreat = null!;
    private RichTextLabel _log = null!;
    private Button _logLatest = null!;
    private CombatInstance? _displayedCombat;
    private CombatInstance? _loggedCombat;
    private long _logRevision = -1;
    private long _historyRevision = -1;

    internal void Bind(GameApplication application, Func<TilePosition, string> locationName, MonsterSheetPresenter monsterSheet)
    {
        _application = application;
        _monsterSheet = monsterSheet;
        _locationName = locationName;
        _partyFilter = GetNode<OptionButton>("%CombatHeroFilter");
        _location = GetNode<Label>("%CombatLocation");
        _state = GetNode<Label>("%CombatState");
        _lineup = GetNode<Control>("%CombatLineup");
        _heroes = GetNode<HBoxContainer>("%CombatHeroes");
        _enemies = GetNode<HBoxContainer>("%CombatEnemies");
        _retreat = GetNode<Button>("%CombatRetreat");
        _log = GetNode<RichTextLabel>("%CombatLog");
        _logLatest = GetNode<Button>("%CombatLogLatest");
        _logLatest.Pressed += () => _log.ScrollToLine(_log.GetLineCount() - 1);

        _partyFilter.ItemSelected += index =>
        {
            application.SelectParty(_partyOptions[(int)index].Id);
            Sync();
        };
        _retreat.Pressed += Retreat;
        GetNode<Button>("%CombatBack").Pressed += () =>
        {
            Hide();
            Closed?.Invoke();
        };
    }

    internal void Open()
    {
        Show();
        Sync();
    }

    internal void Sync()
    {
        foreach (var (partyId, activeCombat) in _application.ActiveCombats)
        {
            _latestCombats[partyId] = activeCombat;
        }

        CacheLastResults();
        if (!Visible)
        {
            return;
        }

        RefreshInspectedMonster();

        SyncPartyOptions();
        var party = _application.Parties.Selected;
        var selectedIndex = _partyOptions.FindIndex(option => option.Id == party?.Id);
        if (_partyFilter.Selected != selectedIndex)
        {
            _partyFilter.Select(selectedIndex);
        }

        CombatInstance? combat = null;
        if (party is not null && selectedIndex >= 0)
        {
            combat = GetActiveCombat(party.Id);
            _location.Text = $"Current location · {_locationName(party.Position)}";
            _state.Text = combat is not null ? "In combat" : DescribeLastResult(party.Id);
        }
        else
        {
            _location.Text = string.Empty;
            _state.Text = _partyOptions.Count > 0 ? "Select a party." : "No party with heroes.";
        }

        _lineup.Visible = combat is not null;
        _retreat.Visible = combat is not null;
        SyncCombatantRows(combat);
        SyncLog(party is not null && selectedIndex >= 0 ? _latestCombats.GetValueOrDefault(party.Id) : null);
    }

    private void Inspect(Combatant monster)
    {
        _inspected = monster;
        _inspectedRevision = _application.Bestiary.Revision;
        _monsterSheet.Open(_application.GetMonsterSheet(monster));
    }

    /// <summary>Keeps the open monster sheet current: a kill during the combat can reveal more of it.</summary>
    private void RefreshInspectedMonster()
    {
        if (_inspected is null || !_monsterSheet.Visible || _inspectedRevision == _application.Bestiary.Revision)
        {
            return;
        }

        _inspectedRevision = _application.Bestiary.Revision;
        _monsterSheet.Display(_application.GetMonsterSheet(_inspected));
    }

    private void SyncPartyOptions()
    {
        var index = 0;
        foreach (var party in DisplayOrder.ByName(_application.Parties.All, party => party.Name))
        {
            if (!party.HasHero)
            {
                continue;
            }

            var option = (party.Id, HeroCount: party.Members.Count);
            if (index == _partyOptions.Count || _partyOptions[index] != option)
            {
                var label = option.HeroCount == 1 ? party.Name : $"{party.Name} · {option.HeroCount} heroes";
                if (index == _partyOptions.Count)
                {
                    _partyOptions.Add(option);
                    _partyFilter.AddItem(label);
                }
                else
                {
                    _partyOptions[index] = option;
                    _partyFilter.SetItemText(index, label);
                }
            }

            index++;
        }

        for (var i = _partyOptions.Count - 1; i >= index; i--)
        {
            _partyOptions.RemoveAt(i);
            _partyFilter.RemoveItem(i);
        }

        _partyFilter.Disabled = _partyOptions.Count == 0;
    }

    private CombatInstance? GetActiveCombat(string partyId) =>
        _application.ActiveCombats.TryGetValue(partyId, out var combat) && combat.State == CombatState.Ongoing
            ? combat
            : null;

    private void Retreat()
    {
        if (_application.Parties.Selected is { } party && GetActiveCombat(party.Id) is not null)
        {
            _application.StopActivity(party.Id);
            Sync();
        }
    }

    private void CacheLastResults()
    {
        var history = _application.ActivityHistory;
        if (history.Revision == _historyRevision)
        {
            return;
        }

        _historyRevision = history.Revision;
        foreach (var entry in history.Entries)
        {
            if (entry.Kind is ActivityEventKind.CombatWon or ActivityEventKind.HeroDefeated or ActivityEventKind.CombatRetreated)
            {
                _lastResults[entry.PartyId] = entry;
            }
        }
    }

    private string DescribeLastResult(string partyId)
    {
        if (!_lastResults.TryGetValue(partyId, out var result))
        {
            return "No combat recorded.";
        }

        var location = _locationName(result.Position);
        return result.Kind switch
        {
            ActivityEventKind.CombatWon => $"Victory · {location}",
            ActivityEventKind.HeroDefeated => $"Defeat · {location}",
            _ => $"Retreated from combat · {location}"
        };
    }

    private void SyncLog(CombatInstance? combat)
    {
        var revision = combat?.EventRevision ?? 0;
        if (ReferenceEquals(combat, _loggedCombat) && revision == _logRevision)
        {
            return;
        }

        _loggedCombat = combat;
        _logRevision = revision;
        var events = combat?.RecentEvents.Where(combatEvent => combatEvent.Type != CombatEventType.Death).ToArray() ?? [];
        _logLatest.Disabled = events.Length == 0;
        _log.Clear();
        if (events.Length == 0)
        {
            _log.AddText(combat is null ? "No combat events this session." : "Waiting for the first action.");
            return;
        }

        for (var index = 0; index < events.Length; index++)
        {
            var color = StatIncreaseColors.Of(events[index].Type);
            if (color is { } tint)
            {
                _log.PushColor(tint);
            }

            _log.AddText(DescribeCombatEvent(events[index]));
            if (color is not null)
            {
                _log.Pop();
            }

            if (index < events.Length - 1)
            {
                _log.AddText("\n");
            }
        }
    }

    private string DescribeCombatEvent(CombatEvent combatEvent)
    {
        var source = combatEvent.Source.Creature.Name;
        var target = combatEvent.Target.Creature.Name;
        return combatEvent.Type switch
        {
            CombatEventType.Hit => $"{source} hit {target} for {combatEvent.Damage:0.##} damage.",
            CombatEventType.Miss => $"{source} missed {target}.",
            CombatEventType.Crit => $"{source} dealt {combatEvent.Damage:0.##} critical damage to {target}.",
            CombatEventType.Counter => $"{source} countered {target}.",
            CombatEventType.Kill => $"{source} defeated {target}.",
            CombatEventType.PowerCastStarted => $"{source} began preparing {PowerDisplayName(combatEvent.Power, combatEvent.PowerId)} on {target}.",
            CombatEventType.PowerCastCancelled => $"{source} lost the target of {PowerDisplayName(combatEvent.Power, combatEvent.PowerId)}.",
            CombatEventType.PowerHit => $"{source} used {PowerDisplayName(combatEvent.Power, combatEvent.PowerId)} on {target} for {combatEvent.Damage:0.##} damage.",
            CombatEventType.Healed => $"{source} used {PowerDisplayName(combatEvent.Power, combatEvent.PowerId)} on {target} and restored {combatEvent.HealedAmount:0.##} life.",
            CombatEventType.SpiritPointsRecovered => $"{source} recovered {combatEvent.RecoveredSpiritPoints} SP.",
            CombatEventType.PowerResisted => $"{target} resisted {PowerDisplayName(combatEvent.Power, combatEvent.PowerId)}.",
            CombatEventType.EffectApplied => $"{source} applied {combatEvent.EffectName} to {target}.",
            CombatEventType.EffectBlocked => $"{combatEvent.EffectName} cannot be applied to {target}: it is innate.",
            CombatEventType.EffectResisted => $"{target} resisted {combatEvent.EffectName}.",
            CombatEventType.EffectFailed => $"{source} failed to apply {combatEvent.EffectName} to {target}.",
            CombatEventType.EffectExpired => $"{combatEvent.EffectName} expired on {target}.",
            CombatEventType.EffectDamage => $"{target} takes {combatEvent.Damage:0.##} damage from {combatEvent.EffectName}.",
            CombatEventType.EffectHealed => $"{target} recovers {combatEvent.HealedAmount:0.##} life from {combatEvent.EffectName}.",
            CombatEventType.SkillIncreased when Enum.TryParse<SkillType>(combatEvent.StatName, out var skill) =>
                $"{source}: {HeroStatusLabels.Skill(skill)} increased to {combatEvent.StatValue:0.##}.",
            CombatEventType.AttributeIncreased when Enum.TryParse<AttributeType>(combatEvent.StatName, out var attribute) =>
                $"{source}: {HeroStatusLabels.Attribute(attribute)} increased to {combatEvent.StatValue:0.##}.",
            _ => throw new ArgumentOutOfRangeException(nameof(combatEvent), combatEvent.Type, "Unknown combat log event.")
        };
    }

    private string PowerDisplayName(CombatPower? power, string? id) =>
        power is { } value ? _application.Powers.Get(value, id).Name : PowerName(power);

    internal static string PowerName(CombatPower? power) => power switch
    {
        CombatPower.Heal => "Heal",
        CombatPower.GoblinPunch => "Goblin Punch",
        _ => "Power"
    };

    private void SyncCombatantRows(CombatInstance? combat)
    {
        if (!ReferenceEquals(combat, _displayedCombat))
        {
            _displayedCombat = combat;
            _combatantRows.Clear();
            ClearRows(_heroes);
            ClearRows(_enemies);

            if (combat is not null)
            {
                AddCombatantRows(_heroes, combat.Heroes, inspectable: false);
                AddCombatantRows(_enemies, combat.Monsters, inspectable: true);
            }
        }

        foreach (var (combatant, label, lifeBar, spiritPoints, spiritBar, mainHandBar, offhandBar, extraBars, castingBar, effects) in _combatantRows)
        {
            var creature = combatant.Creature;
            label.Text = $"{DisplayName(creature)}   {creature.Life:0.#} / {creature.MaxLife:0.#}";
            lifeBar.MaxValue = creature.MaxLife;
            lifeBar.Value = creature.Life;
            spiritPoints.Text = $"SP   {creature.SpiritPoints} / {creature.MaxSpiritPoints}";
            spiritBar.MaxValue = creature.MaxSpiritPoints;
            spiritBar.Value = creature.SpiritPoints;
            mainHandBar.Value = creature.IsAlive ? combatant.MainHandCooldown.Progress : 0;
            if (offhandBar is not null && combatant.OffhandCooldown is { } offhand)
            {
                offhandBar.Value = creature.IsAlive ? offhand.Progress : 0;
            }

            for (var index = 0; index < extraBars.Count; index++)
            {
                extraBars[index].Value = creature.IsAlive ? combatant.ExtraCooldowns[index].Progress : 0;
            }

            var cast = combatant.ActiveCast;
            castingBar.Follow(cast, cast is null ? null : PowerDisplayName(cast.Power, cast.PowerId));
            effects.Text = DescribeEffects(combatant);
            effects.Visible = combatant.ActiveEffects.Count > 0;
        }
    }

    /// <summary>The name of the creature, followed by its rank when it is a Superior or an Elite.</summary>
    private static string DisplayName(Creature creature) =>
        creature.Rank.Rank == MonsterRank.Normal ? creature.Name : $"{creature.Name} ({creature.Rank.Rank})";

    /// <summary>One line per active effect, such as "Slow 12s", green when it helps its bearer, red when it harms and yellow when it does both.</summary>
    private static string DescribeEffects(Combatant combatant) => string.Join("\n", combatant.ActiveEffects.Select(effect =>
    {
        var color = EffectColor(effect.Tone).ToHtml(includeAlpha: false);
        return effect.IsInnate
            ? $"[color=#{color}]{effect.Name}[/color]"
            : $"[color=#{color}]{effect.Name} {Math.Ceiling(effect.RemainingSeconds):0}s[/color]";
    }));

    private static Color EffectColor(EffectTone tone) => tone switch
    {
        EffectTone.Beneficial => BeneficialEffectColor,
        EffectTone.Harmful => HarmfulEffectColor,
        _ => NeutralEffectColor
    };

    private void AddCombatantRows(HBoxContainer container, IReadOnlyList<Combatant> combatants, bool inspectable)
    {
        foreach (var combatant in DisplayOrder.ByName(combatants, combatant => combatant.Creature.Name))
        {
            var panel = new PanelContainer
            {
                ThemeTypeVariation = "ActivityRow",
                CustomMinimumSize = new Vector2(140, 0),
                SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
            if (inspectable)
            {
                var monster = combatant;
                panel.MouseDefaultCursorShape = CursorShape.PointingHand;
                panel.GuiInput += input =>
                {
                    if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
                    {
                        Inspect(monster);
                    }
                };
            }

            var row = new VBoxContainer();
            row.AddThemeConstantOverride("separation", 6);
            var label = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
            var life = new ProgressBar { ThemeTypeVariation = "HealthBar", ShowPercentage = false, Step = 0 };
            row.AddChild(label);
            row.AddChild(life);
            var spiritPoints = new Label { ThemeTypeVariation = "SecondaryLabel" };
            row.AddChild(spiritPoints);
            var spiritBar = new ProgressBar { ThemeTypeVariation = "SpiritBar", ShowPercentage = false, Step = 0 };
            row.AddChild(spiritBar);
            var mainHand = AddAttackBar(row, combatant.MainHandCooldown);
            var offhand = combatant.OffhandCooldown is { } cooldown ? AddAttackBar(row, cooldown) : null;
            var extraWeapons = combatant.ExtraCooldowns.Select(extra => AddAttackBar(row, extra)).ToArray();
            var casting = new CastingBar();
            row.AddChild(casting);
            var effects = new RichTextLabel { BbcodeEnabled = true, FitContent = true, ScrollActive = false, Visible = false };
            row.AddChild(effects);
            panel.AddChild(row);
            container.AddChild(panel);
            _combatantRows.Add(new CombatantRow(combatant, label, life, spiritPoints, spiritBar, mainHand, offhand, extraWeapons, casting, effects));
        }
    }

    private static ProgressBar AddAttackBar(VBoxContainer row, WeaponCooldown cooldown)
    {
        var bar = new ProgressBar
        {
            ThemeTypeVariation = "AttackBar",
            TooltipText = $"Auto attack · {cooldown.Weapon.Name}",
            MouseFilter = MouseFilterEnum.Pass,
            MaxValue = 1,
            ShowPercentage = false,
            Step = 0
        };
        row.AddChild(bar);
        return bar;
    }

    private static void ClearRows(HBoxContainer container)
    {
        foreach (var child in container.GetChildren())
        {
            container.RemoveChild(child);
            child.QueueFree();
        }
    }
}
