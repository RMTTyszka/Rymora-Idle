using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using RymoraLandOfHeroes.Core.CharacterCreation;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.GodotAdapter.Content;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

public partial class CharacterCreationPresenter : Control
{
    private const string RacePlaceholder = "Choose race";
    private const string WeaponPlaceholder = "Choose weapon";
    private const int SkillColumns = 2;

    private readonly List<HeroDraft> _heroes = new();
    private readonly List<Button> _tabs = new();
    private CharacterCreationRules _rules = null!;
    private HeroFactory _heroFactory = null!;
    private float _initialAttributePoints;
    private float _initialSkillPoints;
    private int _selected;
    private LineEdit _name = null!;
    private ChoiceButton<Race> _race = null!;
    private ChoiceButton<WeaponTemplate> _weapon = null!;
    private Label _raceBonuses = null!;
    private Label _weaponInfo = null!;
    private Label _attributePointsLeft = null!;
    private Label _skillPointsLeft = null!;
    private Label _issues = null!;
    private Label _readyCount = null!;
    private Button _start = null!;
    private AllocationTable<AttributeType> _attributeTable = null!;
    private AllocationTable<SkillType> _skillTable = null!;

    internal event Action<IReadOnlyList<HeroDraft>>? Started;
    internal event Action? Closed;

    internal void Bind(GameContent content)
    {
        var config = content.Config;
        _rules = new CharacterCreationRules(config.CharacterCreation);
        _heroFactory = new HeroFactory(config.Progression);
        _initialAttributePoints = config.Progression.InitialAttributePoints;
        _initialSkillPoints = config.Progression.InitialSkillPoints;

        _name = GetNode<LineEdit>("%HeroName");
        _name.MaxLength = _rules.NameMaxLength;
        _name.TextChanged += text =>
        {
            Selected.Name = text;
            Refresh();
        };
        _raceBonuses = GetNode<Label>("%RaceBonuses");
        _weaponInfo = GetNode<Label>("%WeaponInfo");
        _attributePointsLeft = GetNode<Label>("%AttributePointsLeft");
        _skillPointsLeft = GetNode<Label>("%SkillPointsLeft");
        _issues = GetNode<Label>("%Issues");
        _readyCount = GetNode<Label>("%ReadyCount");
        _start = GetNode<Button>("%StartButton");
        _start.Pressed += () => Started?.Invoke(_heroes.ToArray());
        GetNode<Button>("%BackButton").Pressed += () =>
        {
            Hide();
            Closed?.Invoke();
        };

        var races = DisplayOrder.ByName(content.Races.Where(race => race.IsHeroRace), race => race.Name);
        _race = new ChoiceButton<Race>(GetNode<OptionButton>("%RaceChoice"), RacePlaceholder, races, race => race.Name, race =>
        {
            Selected.Race = race;
            Refresh();
        });
        var weapons = DisplayOrder.ByName(
            content.Weapons.GetAllWeapons().Where(weapon => Equipment.CanEquip(EquipmentSlot.MainHand, weapon)), weapon => weapon.Name);
        _weapon = new ChoiceButton<WeaponTemplate>(GetNode<OptionButton>("%WeaponChoice"), WeaponPlaceholder, weapons, weapon => weapon.Name,
            weapon =>
            {
                Selected.Weapon = weapon;
                Refresh();
            });

        _attributeTable = new AllocationTable<AttributeType>(
            GetNode<GridContainer>("%AttributeRows"), HeroStatusLabels.Attribute, groupsPerRow: 1, showRace: true, Refresh);
        _skillTable = new AllocationTable<SkillType>(
            GetNode<GridContainer>("%SkillRows"), HeroStatusLabels.Skill, SkillColumns, showRace: false, Refresh);
        BuildTabs();
    }

    /// <summary>Shows the screen with new, empty heroes.</summary>
    internal void Open()
    {
        _heroes.Clear();
        _heroes.AddRange(Enumerable.Range(0, _rules.HeroCount).Select(_ => _rules.CreateDraft()));
        _selected = 0;
        Show();
        ShowSelectedHero();
    }

    private HeroDraft Selected => _heroes[_selected];

    private void BuildTabs()
    {
        var container = GetNode<HBoxContainer>("%HeroTabs");
        var selection = new ButtonGroup();
        for (var index = 0; index < _rules.HeroCount; index++)
        {
            var heroIndex = index;
            var tab = new Button
            {
                ButtonGroup = selection,
                CustomMinimumSize = new Vector2(190, 0),
                ToggleMode = true
            };
            tab.Pressed += () =>
            {
                _selected = heroIndex;
                ShowSelectedHero();
            };
            container.AddChild(tab);
            _tabs.Add(tab);
        }
    }

    /// <summary>Loads the selected hero's choices into the controls that are not rebuilt by <see cref="Refresh"/>.</summary>
    private void ShowSelectedHero()
    {
        _name.Text = Selected.Name;
        _race.Select(Selected.Race);
        _weapon.Select(Selected.Weapon);
        Refresh();
    }

    private void Refresh()
    {
        var hero = Selected;
        _raceBonuses.Text = CharacterCreationLabels.RaceBonuses(hero.Race);
        _weaponInfo.Text = CharacterCreationLabels.Weapon(hero.Weapon);
        var race = hero.Race is { IsHeroRace: true } ? hero.Race : null;
        _attributeTable.Refresh(hero.Attributes, _initialAttributePoints,
            attribute => race?.AttributeBonuses.GetValueOrDefault(attribute) ?? 0, _heroFactory.CreateAttributes(race, hero.Attributes));
        _skillTable.Refresh(hero.Skills, _initialSkillPoints, null, _heroFactory.CreateSkills(hero.Skills));
        _attributePointsLeft.Text = $"Points left {hero.Attributes.Remaining}";
        _skillPointsLeft.Text = $"Points left {hero.Skills.Remaining}";
        _issues.Text = string.Join(" · ", _rules.Validate(hero, _heroes).Select(CharacterCreationLabels.Issue));
        RefreshTabs();
    }

    private void RefreshTabs()
    {
        var ready = 0;
        for (var index = 0; index < _tabs.Count; index++)
        {
            var isReady = _rules.Validate(_heroes[index], _heroes).Count == 0;
            ready += isReady ? 1 : 0;
            var name = _heroes[index].TrimmedName;
            _tabs[index].Text = $"{(name.Length == 0 ? $"Hero {index + 1}" : name)}\n{(isReady ? "Ready" : "Incomplete")}";
            _tabs[index].SetPressedNoSignal(index == _selected);
        }

        _readyCount.Text = $"{ready} of {_rules.HeroCount} ready";
        _start.Disabled = !_rules.CanStart(_heroes);
    }
}
