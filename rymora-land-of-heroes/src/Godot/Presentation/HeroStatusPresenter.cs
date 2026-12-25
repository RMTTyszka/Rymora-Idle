using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Party;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

public partial class HeroStatusPresenter : PanelContainer
{
    internal event Action<Creature>? StrategyRequested;

    private readonly List<(Creature Hero, Button Button)> _heroes = new();
    private GameApplication _application = null!;
    private Func<GameParty, string> _describeActivity = null!;
    private Func<TilePosition, string> _locationName = null!;
    private Creature? _selectedHero;
    private Label _heroName = null!;
    private Label _activity = null!;
    private Button _strategy = null!;
    private Label _partyRole = null!;
    private Label _location = null!;
    private Label _program = null!;
    private Label _life = null!;
    private Label _spiritPoints = null!;
    private ProgressBar _lifeBar = null!;
    private ProgressBar _spiritBar = null!;
    private readonly Dictionary<EquipmentSlot, (Label Item, Button TakeOff)> _slots = new();
    private TabContainer _tabs = null!;
    private Dictionary<AttributeType, Label> _attributes = null!;
    private Dictionary<SkillType, Label> _skills = null!;
    private Dictionary<PropertyType, Label> _properties = null!;
    private VBoxContainer _knowledge = null!;
    private Creature? _knowledgeShownFor;
    private (int Powers, int Conditions, int Values, string ActivePassives, string AnimalPassives, bool InCombat) _knowledgeState;
    private VBoxContainer _backpackRows = null!;
    private HeroLoadView _load = null!;
    private HeroBackpackList? _backpack;
    private Creature? _backpackShownFor;

    internal void Bind(
        GameApplication application, Func<GameParty, string> describeActivity, Func<TilePosition, string> locationName)
    {
        _application = application;
        _describeActivity = describeActivity;
        _locationName = locationName;
        _heroName = GetNode<Label>("%StatusName");
        _activity = GetNode<Label>("%StatusActivity");
        _strategy = GetNode<Button>("%StatusStrategy");
        _strategy.Pressed += () =>
        {
            if (_selectedHero is { } hero)
            {
                StrategyRequested?.Invoke(hero);
            }
        };
        _partyRole = GetNode<Label>("%StatusPartyRole");
        _location = GetNode<Label>("%StatusLocation");
        _program = GetNode<Label>("%StatusProgram");
        _life = GetNode<Label>("%StatusLife");
        _spiritPoints = GetNode<Label>("%StatusSpiritPoints");
        _lifeBar = GetNode<ProgressBar>("%StatusLifeBar");
        _spiritBar = GetNode<ProgressBar>("%StatusSpiritBar");
        BuildEquipmentSlots(GetNode<VBoxContainer>("%StatusEquipmentSlots"));
        _tabs = GetNode<TabContainer>("%StatusTabs");
        _tabs.TabChanged += _ => Sync();

        var roster = GetNode<VBoxContainer>("%StatusHeroList");
        var selection = new ButtonGroup();
        foreach (var hero in DisplayOrder.ByName(application.Parties.All.SelectMany(party => party.Members), hero => hero.Name))
        {
            var button = new Button
            {
                Alignment = HorizontalAlignment.Left,
                ButtonGroup = selection,
                CustomMinimumSize = new Vector2(0, 80),
                ToggleMode = true
            };
            button.Pressed += () =>
            {
                if (FindParty(hero) is { } currentParty)
                {
                    _selectedHero = hero;
                    application.SelectParty(currentParty.Id);
                    Sync();
                }
            };
            roster.AddChild(button);
            _heroes.Add((hero, button));
        }

        _attributes = BuildStatTable<AttributeType>(GetNode<VBoxContainer>("%StatusAttributes"), "Attribute", HeroStatusLabels.Attribute);
        _skills = BuildStatTable<SkillType>(GetNode<VBoxContainer>("%StatusSkills"), "Skill", HeroStatusLabels.Skill);
        _properties = BuildStatTable<PropertyType>(GetNode<VBoxContainer>("%StatusProperties"), "Property", HeroStatusLabels.Property);
        _knowledge = GetNode<VBoxContainer>("%StatusPowers");
        BuildBackpack(GetNode<VBoxContainer>("%StatusInventory"));
    }

    /// <summary>One row for each slot a hero wears gear in: its name, the piece worn and a button to take it off.</summary>
    private void BuildEquipmentSlots(VBoxContainer panel)
    {
        foreach (var slot in Equipment.HeroSlots)
        {
            var caption = new Label { Text = HeroStatusLabels.Slot(slot), ThemeTypeVariation = "SecondaryLabel" };
            var item = new Label { SizeFlagsHorizontal = SizeFlags.ExpandFill, AutowrapMode = TextServer.AutowrapMode.WordSmart };
            var takeOff = new Button { Text = "Take off", SizeFlagsVertical = SizeFlags.ShrinkCenter, CustomMinimumSize = new Vector2(84, 0) };
            takeOff.Pressed += () =>
            {
                if (_selectedHero is { } hero && _application.UnequipItem(hero, slot))
                {
                    Sync();
                }
            };
            var line = new HBoxContainer();
            line.AddThemeConstantOverride("separation", 8);
            line.AddChild(item);
            line.AddChild(takeOff);
            var entry = new VBoxContainer();
            entry.AddThemeConstantOverride("separation", 2);
            entry.AddChild(caption);
            entry.AddChild(line);
            panel.AddChild(entry);
            _slots.Add(slot, (item, takeOff));
        }
    }

    private void BuildBackpack(VBoxContainer tab)
    {
        _load = new HeroLoadView();
        _backpackRows = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _backpackRows.AddThemeConstantOverride("separation", 8);
        tab.AddChild(_load.Root);
        tab.AddChild(new HSeparator());
        tab.AddChild(_backpackRows);
    }

    internal void Open()
    {
        var selectedParty = _application.Parties.Selected;
        if (_selectedHero is null || selectedParty?.Members.Contains(_selectedHero) != true)
        {
            _selectedHero = selectedParty?.Leader
                ?? _heroes.Select(row => row.Hero).FirstOrDefault(hero => hero.Id == selectedParty?.OriginalHeroId)
                ?? _selectedHero
                ?? _heroes.FirstOrDefault().Hero;
        }

        _knowledgeShownFor = null;
        _backpackShownFor = null;
        Show();
        Sync();
    }

    internal void Sync()
    {
        if (!Visible)
        {
            return;
        }

        foreach (var (member, button) in _heroes)
        {
            var party = FindParty(member);
            button.Visible = party is not null;
            if (party is not null)
            {
                button.Text = $"{member.Name}\n{DescribeActivity(party, member)}\n{FormatLife(member)} life";
            }

            button.SetPressedNoSignal(member == _selectedHero);
        }

        if (_selectedHero is not { } hero || FindParty(hero) is not { } selected)
        {
            _strategy.Disabled = true;
            return;
        }

        _strategy.Disabled = false;

        _heroName.Text = hero.Name;
        _activity.Text = DescribeActivity(selected, hero);
        var role = selected.Leader == hero ? "Leader" : "Member";
        _partyRole.Text = $"{role} · Party {selected.Name}";
        _location.Text = $"Location   {_locationName(selected.Position)}";
        var program = selected.Automation;
        _program.Text = program.Recording is not null
            ? "Recording macro"
            : program.Program.Steps.Count == 0 ? "No program" : $"Program   {MacrosPresenter.FormatProgramState(program.Runner.State)}";
        _life.Text = $"Life   {FormatLife(hero)}";
        _spiritPoints.Text = $"Spirit Points   {hero.SpiritPoints} / {hero.MaxSpiritPoints}";
        _lifeBar.MaxValue = hero.MaxLife;
        _lifeBar.Value = hero.Life;
        _spiritBar.MaxValue = hero.MaxSpiritPoints;
        _spiritBar.Value = hero.SpiritPoints;
        SyncEquipment(hero);

        switch (_tabs.CurrentTab)
        {
            case 0:
                SyncStats(_attributes, hero.Attributes);
                break;
            case 1:
                SyncStats(_skills, hero.Skills);
                break;
            case 2:
                SyncProperties(hero);
                break;
            case 3:
                SyncKnowledge(hero, selected.IsInCombat);
                break;
            case 4:
                SyncBackpack(hero);
                break;
        }
    }

    private void SyncEquipment(Creature hero)
    {
        var canChange = _application.CanChangeEquipment(hero);
        foreach (var (slot, (item, takeOff)) in _slots)
        {
            var worn = hero.Equipment.Get(slot);
            item.Text = FormatEquipment(hero, slot, worn);
            item.ThemeTypeVariation = worn is null ? "SecondaryLabel" : "";
            takeOff.Visible = worn is not null;
            takeOff.Disabled = !canChange;
        }
    }

    /// <summary>The backpack list belongs to one hero, so it is made again when another hero is shown.</summary>
    private void SyncBackpack(Creature hero)
    {
        if (_backpackShownFor != hero)
        {
            _backpackShownFor = hero;
            _backpack = new HeroBackpackList(_application, hero, _backpackRows, canEquip: true);
        }

        _load.Sync(_application, hero);
        _backpack!.Sync();
    }

    private void SyncKnowledge(Creature hero, bool inCombat)
    {
        var knowledge = hero.Knowledge;
        var animal = hero.Companion?.Creature;
        var state = (knowledge.PowerIds.Count, knowledge.Conditions.Count, knowledge.Values.Count,
            string.Join(',', knowledge.ActivePassiveIds.Order(StringComparer.OrdinalIgnoreCase)),
            animal is null ? string.Empty : $"{animal.Id}:{string.Join(',', animal.Knowledge.ActivePassiveIds.Order(StringComparer.OrdinalIgnoreCase))}",
            inCombat);
        if (_knowledgeShownFor == hero && _knowledgeState == state)
        {
            return;
        }

        _knowledgeShownFor = hero;
        _knowledgeState = state;
        foreach (var child in _knowledge.GetChildren())
        {
            _knowledge.RemoveChild(child);
            child.QueueFree();
        }

        var learned = DisplayOrder.ByName(_application.Powers.All.Where(power => knowledge.KnowsPower(power.Id)), power => power.Name).ToArray();
        AddPowerGroup(hero, learned.Where(power => !power.IsPassive), inCombat);
        AddPassivePowerGroup(hero, learned.Where(power => power.IsPassive), inCombat, canUnlearn: true);
        if (animal is not null)
        {
            AddAnimalPassivePowers(animal, inCombat);
        }
        AddKnowledgeGroup("Conditions", "No conditions learned", DisplayOrder.ByName(knowledge.Conditions.Select(CombatStrategyLabels.Condition), name => name));
        AddKnowledgeGroup("Values", "No values learned", knowledge.Values.OrderBy(value => value.Kind)
            .ThenBy(value => value.Kind == CombatValueKind.LifePercent ? value.LifePercent : 0)
            .ThenBy(value => CombatStrategyLabels.Value(value, _application.CombatValues), DisplayOrder.NameComparer)
            .Select(value => CombatStrategyLabels.ValueWithContext(value, _application.CombatValues)));
    }

    private void AddKnowledgeGroup(string title, string emptyText, IEnumerable<string> entries)
    {
        AddStatRow(_knowledge, title, "", heading: true);
        var names = entries.ToArray();
        if (names.Length == 0)
        {
            AddEmptyKnowledgeLabel(emptyText);
        }
        foreach (var name in names)
        {
            _knowledge.AddChild(new Label { Text = name, CustomMinimumSize = new Vector2(0, 27) });
        }
        AddKnowledgeSpacer();
    }

    /// <summary>Trained powers can be unlearned so they can be taught to another hero.</summary>
    private void AddPowerGroup(Creature hero, IEnumerable<PowerDefinition> powers, bool inCombat)
    {
        AddStatRow(_knowledge, "Powers", "", heading: true);
        var learned = powers.ToArray();
        if (learned.Length == 0)
        {
            AddEmptyKnowledgeLabel("No powers learned");
        }
        foreach (var power in learned)
        {
            var row = new HBoxContainer { CustomMinimumSize = new Vector2(0, 33) };
            row.AddChild(new Label { Text = power.Name, SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter });
            row.AddChild(CreateUnlearnButton(hero, power, inCombat));
            _knowledge.AddChild(row);
        }
        AddKnowledgeSpacer();
    }

    /// <summary>The hero's animal turns its passive powers on and off like a hero; it was born with them, so it cannot unlearn them.</summary>
    private void AddAnimalPassivePowers(Creature animal, bool inCombat)
    {
        var passives = DisplayOrder.ByName(_application.Powers.All.Where(power => power.IsPassive && animal.Knowledge.KnowsPower(power.Id)),
            power => power.Name).ToArray();
        if (passives.Length == 0)
        {
            return;
        }

        AddStatRow(_knowledge, $"{animal.Name} (animal)", "", heading: true);
        AddPassivePowerGroup(animal, passives, inCombat, canUnlearn: false);
    }

    /// <summary>Passive powers are listed by category; each can be turned on or off outside combat, one active per category.</summary>
    private void AddPassivePowerGroup(Creature creature, IEnumerable<PowerDefinition> powers, bool inCombat, bool canUnlearn)
    {
        var learned = powers.ToArray();
        if (learned.Length == 0)
        {
            return;
        }

        foreach (var category in learned.GroupBy(power => power.PassiveCategory!.Value).OrderBy(group => group.Key))
        {
            AddStatRow(_knowledge, EnumLabels.Words(category.Key), "", heading: true);
            foreach (var power in category)
            {
                var active = creature.Knowledge.IsPassiveActive(power.Id);
                var row = new HBoxContainer { CustomMinimumSize = new Vector2(0, 33) };
                row.AddChild(new Label
                {
                    Text = active ? $"{power.Name} (active)" : power.Name,
                    SizeFlagsHorizontal = SizeFlags.ExpandFill,
                    SizeFlagsVertical = SizeFlags.ShrinkCenter
                });
                row.AddChild(CreateToggleButton(creature, power, active, inCombat));
                if (canUnlearn)
                {
                    row.AddChild(CreateUnlearnButton(creature, power, inCombat));
                }
                _knowledge.AddChild(row);
            }
            AddKnowledgeSpacer();
        }
    }

    private Button CreateToggleButton(Creature creature, PowerDefinition power, bool active, bool inCombat)
    {
        var toggle = new Button
        {
            Text = active ? "Deactivate" : "Activate",
            CustomMinimumSize = new Vector2(100, 0),
            Disabled = inCombat,
            TooltipText = inCombat ? "Unavailable during combat." : ""
        };
        toggle.Pressed += () =>
        {
            var changed = active ? _application.DeactivatePassivePower(creature, power.Id) : _application.ActivatePassivePower(creature, power.Id);
            if (changed)
            {
                Sync();
            }
        };
        return toggle;
    }

    private Button CreateUnlearnButton(Creature hero, PowerDefinition power, bool inCombat)
    {
        var unlearn = new Button
        {
            Text = "Unlearn",
            CustomMinimumSize = new Vector2(100, 0),
            Disabled = inCombat,
            TooltipText = inCombat ? "Unavailable during combat." : ""
        };
        unlearn.Pressed += () =>
        {
            if (_application.UnlearnPower(hero, power.Id))
            {
                Sync();
            }
        };
        return unlearn;
    }

    private void AddEmptyKnowledgeLabel(string text) =>
        _knowledge.AddChild(new Label { Text = text, ThemeTypeVariation = "SecondaryLabel", CustomMinimumSize = new Vector2(0, 27) });

    private void AddKnowledgeSpacer() => _knowledge.AddChild(new Control { CustomMinimumSize = new Vector2(0, 8) });

    private GameParty? FindParty(Creature hero) =>
        _application.Parties.All.FirstOrDefault(party => party.Members.Contains(hero));

    private string DescribeActivity(GameParty party, Creature hero)
    {
        if (!hero.IsAlive && !party.IsDefeated)
        {
            return "Defeated";
        }
        if (party.Leader != hero && !party.IsInCombat
            && party.ActionQueue.CurrentOrNextRequest?.ActionType is { } action && GatheringAction.IsGathering(action))
        {
            return "Following the party";
        }

        return _describeActivity(party);
    }

    private static Dictionary<TStat, Label> BuildStatTable<TStat>(
        VBoxContainer table, string category, Func<TStat, string> displayName) where TStat : struct, Enum
    {
        AddStatRow(table, category, "Points", heading: true);
        var rows = new Dictionary<TStat, Label>();
        foreach (var stat in DisplayOrder.ByName(Enum.GetValues<TStat>(), displayName))
        {
            rows.Add(stat, AddStatRow(table, displayName(stat), "", heading: false));
        }
        return rows;
    }

    private static Label AddStatRow(VBoxContainer table, string name, string pointsText, bool heading)
    {
        var row = new HBoxContainer { CustomMinimumSize = new Vector2(0, 27) };
        var nameLabel = new Label { Text = name, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var points = new Label
        {
            Text = pointsText, HorizontalAlignment = HorizontalAlignment.Right, CustomMinimumSize = new Vector2(62, 0)
        };
        if (heading)
        {
            nameLabel.ThemeTypeVariation = "SecondaryLabel";
            points.ThemeTypeVariation = "SecondaryLabel";
        }

        row.AddChild(nameLabel);
        row.AddChild(points);
        table.AddChild(row);
        return points;
    }

    private static void SyncStats<TStat>(
        Dictionary<TStat, Label> rows, StatBlock<TStat> stats) where TStat : struct, Enum
    {
        foreach (var (type, points) in rows)
        {
            points.Text = $"{stats[type].Points:0.##}";
        }
    }

    /// <summary>A property shows its own points plus what the hero's race gives, the part of the total that does not come from gear or effects.</summary>
    private void SyncProperties(Creature hero)
    {
        foreach (var (type, points) in _properties)
        {
            points.Text = $"{hero.Properties[type].Points + hero.InnateBonus(type):0.##}";
        }
    }

    private static string FormatLife(Creature hero) => $"{hero.Life:0.#} / {hero.MaxLife:0.#}";

    /// <summary>The item and its level, then on a second line what that level gives, when it gives anything.</summary>
    private static string FormatEquipment(Creature hero, EquipmentSlot slot, IEquipmentInstance? item)
    {
        if (item is null)
        {
            return "Empty";
        }

        var title = $"{EquipmentName(item)} · Level {item.Level}";
        var bonuses = hero.BonusesOf(slot, item).Select(HeroStatusLabels.ItemBonus).ToList();
        if (item is SlottedEquipmentInstance { Shield: { HitPenalty: > 0 } shield })
        {
            bonuses.Add(HeroStatusLabels.ShieldHitPenalty(shield.HitPenalty));
        }

        return bonuses.Count == 0 ? title : $"{title}\n{string.Join(", ", bonuses)}";
    }

    private static string EquipmentName(IEquipmentInstance item) => item switch
    {
        WeaponInstance { Material: { } material } => HeroDashboardPresenter.CraftedName(item.Name, material),
        ArmorInstance { Material: { } material } => HeroDashboardPresenter.CraftedName(item.Name, material),
        SlottedEquipmentInstance { Material: { } material } => HeroDashboardPresenter.CraftedName(item.Name, material),
        _ => item.Name
    };
}
