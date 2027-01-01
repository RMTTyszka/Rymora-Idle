using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

public partial class HeroHistoryPresenter : PanelContainer
{
    private const string AllHeroes = "All heroes";


    private readonly PickerModal _heroPicker = new();
    private PickerChoice[] _heroChoices = [];
    private string? _heroId;
    private readonly List<(PanelContainer Panel, Label Time, Label Hero, Label Details)> _rows = new();
    private GameApplication _application = null!;
    private Func<TilePosition, string> _locationName = null!;
    private Button _filter = null!;
    private CheckBox _advanced = null!;
    private Label _empty = null!;
    private ScrollContainer _scroll = null!;
    private VBoxContainer _list = null!;
    private Button _statistics = null!;
    private VBoxContainer _statisticsRows = null!;
    private long _statisticsRevision = -1;
    private long _renderedRevision = -1;

    internal void Bind(GameApplication application, Func<TilePosition, string> locationName)
    {
        _application = application;
        _locationName = locationName;
        _filter = GetNode<Button>("%HeroFilter");
        _advanced = GetNode<CheckBox>("%AdvancedHistory");
        _empty = GetNode<Label>("%HistoryEmpty");
        _scroll = GetNode<ScrollContainer>("%HistoryScroll");
        _list = GetNode<VBoxContainer>("%HistoryRows");
        _statistics = GetNode<Button>("%HistoryStatistics");
        _statisticsRows = GetNode<VBoxContainer>("%StatisticsRows");
        _statistics.Toggled += ShowStatistics;
        _heroChoices = [new PickerChoice(null, AllHeroes), .. DisplayOrder.ByName(application.Parties.All.SelectMany(party => party.Members), hero => hero.Name)
            .Select(hero => new PickerChoice(hero.Id, hero.Name))];
        AddChild(_heroPicker);
        ShowHeroFilter();
        _filter.Pressed += () => _heroPicker.Open("Filter by hero", _heroChoices, _heroId, id =>
        {
            _heroId = id;
            ShowHeroFilter();
            _renderedRevision = -1;
            _scroll.ScrollVertical = 0;
            Sync();
        });

        _advanced.SetPressedNoSignal(application.ActivityHistory.AdvancedEnabled);
        _advanced.Toggled += enabled =>
        {
            application.SetAdvancedHistoryEnabled(enabled);
            _scroll.ScrollVertical = 0;
            Sync();
        };

    }

    private void ShowHeroFilter() =>
        _filter.Text = _heroChoices.First(choice => choice.Id == _heroId).Title;

    internal void Open()
    {
        Show();
        Sync();
        _scroll.ScrollVertical = 0;
    }

    internal void Sync()
    {
        if (!Visible)
        {
            return;
        }

        if (_statistics.ButtonPressed)
        {
            SyncStatistics();
            return;
        }

        var history = _application.ActivityHistory;
        if (_renderedRevision == history.Revision)
        {
            return;
        }

        _renderedRevision = history.Revision;
        _advanced.SetPressedNoSignal(history.AdvancedEnabled);
        var entries = history.AdvancedEnabled ? history.EntriesWithRolls : history.Entries;
        var index = 0;
        foreach (var entry in entries.Reverse())
        {
            if (entry.Roll is { Kind: RollKind.MaterialSelection or RollKind.BonusMaterial })
            {
                continue;
            }

            var party = _application.Parties.Get(entry.PartyId);
            if (_heroId is not null && entry.HeroIds?.Contains(_heroId) != true)
            {
                continue;
            }

            var row = index < _rows.Count ? _rows[index] : AddRow();
            row.Time.Text = FormatTime(entry.PlayTimeSeconds);
            row.Hero.Text = entry.ActorName ?? party.Name;
            var roll = entry.Roll;
            row.Details.ThemeTypeVariation = roll.HasValue ? "SecondaryLabel" : "";
            row.Details.Text = roll is { } result ? DescribeRoll(result) : Describe(entry);
            if (!roll.HasValue && StatIncreaseColors.Of(entry.Kind) is { } color)
            {
                row.Details.AddThemeColorOverride("font_color", color);
            }
            else
            {
                row.Details.RemoveThemeColorOverride("font_color");
            }

            row.Panel.Show();
            index++;
        }

        for (var i = index; i < _rows.Count; i++)
        {
            _rows[i].Panel.Hide();
        }

        _empty.Visible = index == 0;
        _scroll.Visible = index > 0;
    }

    private void ShowStatistics(bool enabled)
    {
        GetNode<Label>("Content/Header/Title").Text = enabled ? "Combat statistics" : "Activity history";
        _statistics.Text = enabled ? "Activities" : "Statistics";
        GetNode<Control>("Content/Filters").Visible = !enabled;
        GetNode<ScrollContainer>("%StatisticsScroll").Visible = enabled;
        _empty.Hide();
        _scroll.Hide();
        _renderedRevision = -1;
        Sync();
    }

    private void SyncStatistics()
    {
        var statistics = _application.CombatStatistics;
        if (_statisticsRevision == statistics.Revision)
        {
            return;
        }

        _statisticsRevision = statistics.Revision;
        foreach (var child in _statisticsRows.GetChildren())
        {
            _statisticsRows.RemoveChild(child);
            child.QueueFree();
        }

        AddStatisticsGroup("Monsters slain", statistics.MonstersKilled);
        AddStatisticsGroup("Encounters faced", statistics.EncountersFaced);
    }

    private void AddStatisticsGroup(string title, IReadOnlyCollection<CombatCount> counts)
    {
        _statisticsRows.AddChild(new Label { Text = title, ThemeTypeVariation = "StatusLabel" });
        if (counts.Count == 0)
        {
            _statisticsRows.AddChild(new Label { Text = "No records yet.", ThemeTypeVariation = "SecondaryLabel" });
            return;
        }

        foreach (var entry in DisplayOrder.ByName(counts, entry => entry.Name))
        {
            var panel = new PanelContainer { ThemeTypeVariation = "ActivityRow" };
            var row = new HBoxContainer();
            row.AddChild(new Label
            {
                Text = entry.Name,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                AutowrapMode = TextServer.AutowrapMode.WordSmart
            });
            row.AddChild(new Label { Text = $"{entry.Count:N0}" });
            panel.AddChild(row);
            _statisticsRows.AddChild(panel);
        }
    }

    private (PanelContainer Panel, Label Time, Label Hero, Label Details) AddRow()
    {
        var panel = new PanelContainer { ThemeTypeVariation = "ActivityRow" };
        var cells = new HBoxContainer();
        cells.AddThemeConstantOverride("separation", 14);
        var time = new Label { ThemeTypeVariation = "SecondaryLabel", CustomMinimumSize = new Vector2(86, 0) };
        var hero = new Label { ThemeTypeVariation = "StatusLabel", CustomMinimumSize = new Vector2(94, 0) };
        var details = new Label { SizeFlagsHorizontal = SizeFlags.ExpandFill, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        cells.AddChild(time);
        cells.AddChild(hero);
        cells.AddChild(details);
        panel.AddChild(cells);
        _list.AddChild(panel);
        var row = (panel, time, hero, details);
        _rows.Add(row);
        return row;
    }

    private string Describe(ActivityHistoryEntry entry)
    {
        var location = _locationName(entry.Position);
        var material = HeroDashboardPresenter.MaterialName(entry.Subject ?? "", entry.MaterialKind)
            + (entry.Level is { } level ? $" (level {level})" : "");
        var crafted = entry.Material is { } craftMaterial ? HeroDashboardPresenter.CraftedName(entry.Subject ?? "", craftMaterial) : material;
        return entry.Kind switch
        {
            ActivityEventKind.TravelStarted => $"Left for {location}",
            ActivityEventKind.TravelArrived => $"Arrived at {location}",
            ActivityEventKind.TravelCanceled => "Canceled the trip",
            ActivityEventKind.TravelReturning => $"Canceled the trip and started returning to {location}",
            ActivityEventKind.TravelReturned => $"Finished returning to {location}",
            ActivityEventKind.SpiritTravelStarted => $"Left as a spirit for {location}",
            ActivityEventKind.SpiritArrived => $"Arrived as a spirit at {location}",
            ActivityEventKind.MiningStarted => $"Started mining · {location}",
            ActivityEventKind.WoodcuttingStarted => $"Started cutting wood · {location}",
            ActivityEventKind.HuntingStarted => $"Started hunting · {location}",
            ActivityEventKind.FishingStarted => $"Started fishing · {location}",
            ActivityEventKind.HerbGatheringStarted => $"Started gathering herbs · {location}",
            ActivityEventKind.ProspectingStarted => $"Started prospecting · {location}",
            ActivityEventKind.StableCollectionStarted => $"Started collecting from the stable · {location}",
            ActivityEventKind.ItemGathered => $"Gathered {entry.Quantity:N0} × {material} · {location}",
            ActivityEventKind.CollectionFailed => entry.Quantity == 1
                ? $"Gathering failed · {location}"
                : $"{entry.Quantity:N0} failed gathering attempts · {location}",
            ActivityEventKind.ItemSold => $"Sold {entry.Quantity:N0} × {crafted} for {_application.Config.Currency.Format(entry.Coins)} · {location}",
            ActivityEventKind.ItemLooted => $"Looted {entry.Quantity:N0} × {crafted} · {location}",
            ActivityEventKind.LootLeftOnGround => $"Left {entry.Quantity:N0} × {crafted} on the ground · {location}",
            ActivityEventKind.ItemDiscarded => $"Threw away {entry.Quantity:N0} × {crafted} · {location}",
            ActivityEventKind.ItemUsed => $"Used {entry.Subject} · {location}",
            ActivityEventKind.HeroKilledByEffect => $"Died from {entry.Subject} · {location}",
            ActivityEventKind.SkillIncreased when Enum.TryParse<SkillType>(entry.Subject, out var skill) =>
                $"{HeroStatusLabels.Skill(skill)} increased to {entry.Value:0.##}",
            ActivityEventKind.AttributeIncreased when Enum.TryParse<AttributeType>(entry.Subject, out var attribute) =>
                $"{HeroStatusLabels.Attribute(attribute)} increased to {entry.Value:0.##}",
            ActivityEventKind.ActivityStopped => $"Stopped the activity · {location}",
            ActivityEventKind.AnimalTamed => $"Tamed {entry.Subject} (level {entry.Level}) · {location}",
            ActivityEventKind.AnimalTamingFailed => entry.Quantity <= 1
                ? $"Failed to tame an animal · {location}"
                : $"{entry.Quantity:N0} failed taming attempts · {location}",
            ActivityEventKind.AnimalTrained => $"Trained {entry.Subject} (+1 point)",
            ActivityEventKind.AnimalReleased => $"Released {entry.Subject} · {location}",
            ActivityEventKind.AnimalDied => $"{entry.Subject} died · {location}",
            ActivityEventKind.AnimalRanAway => $"Tamed {entry.Subject} (level {entry.Level}), but it ran away · {location}",
            ActivityEventKind.HousePermitBought => $"Bought the Building Charter for {entry.Subject} for {_application.Config.Currency.Format(entry.Coins)} · {location}",
            ActivityEventKind.WorkstationStarted => $"Started installing the {entry.Subject} in the house · {location}",
            ActivityEventKind.WorkstationInstalled => $"Installed the {entry.Subject} in the house · {location}",
            ActivityEventKind.FurniturePlaced => $"Placed {entry.Quantity:N0} × {crafted} in the house · {location}",
            ActivityEventKind.SeedPlanted => $"Planted {entry.Quantity:N0} × {crafted} in the garden · {location}",
            ActivityEventKind.FurnitureTaken => $"Took {entry.Quantity:N0} × {crafted} from the house furniture · {location}",
            ActivityEventKind.HouseStarted => $"Started building the house: {entry.Subject} · {location}",
            ActivityEventKind.HouseBuilt => $"Finished the house: {entry.Subject} · {location}",
            ActivityEventKind.ItemStored => $"Stored {entry.Quantity:N0} × {crafted} in the house · {location}",
            ActivityEventKind.ItemTaken => $"Took {entry.Quantity:N0} × {crafted} from the house · {location}",
            ActivityEventKind.ItemPlacedInSite => $"Put {entry.Quantity:N0} × {crafted} into the building site · {location}",
            ActivityEventKind.AnimalKept => $"Left {entry.Subject} at the house · {location}",
            ActivityEventKind.AnimalTaken => $"Took {entry.Subject} from the house · {location}",
            ActivityEventKind.ExplorationStarted => $"Started exploring · {location}",
            ActivityEventKind.BossAppeared => $"The boss {entry.Subject} appeared · {location}",
            ActivityEventKind.PlaceLevelReached => $"Reached level {entry.Level} · {location}",
            ActivityEventKind.Gossip => $"Gossip · {location}\n{entry.Subject}",
            ActivityEventKind.CombatStarted => $"Entered combat against {entry.Subject} · {location}",
            ActivityEventKind.CombatRetreated => $"Retreated from combat · {location}",
            ActivityEventKind.CombatWon => $"Won the combat · {location}",
            ActivityEventKind.HeroDefeated => $"Was defeated in combat · {location}",
            ActivityEventKind.HeroRevived => $"Revived at the church · {location}",
            ActivityEventKind.ProgramStarted => "Started the program",
            ActivityEventKind.ProgramResumed => "Resumed the program",
            ActivityEventKind.ProgramPaused => "Paused the program",
            ActivityEventKind.ProgramEnded => "Ended the program",
            ActivityEventKind.ProgramFailed => $"Program interrupted · {entry.Subject}",
            ActivityEventKind.HeroJoinedParty => $"Joined party {entry.Subject}",
            ActivityEventKind.HeroLeftParty => $"Left party {entry.Subject}",
            ActivityEventKind.PartyLeaderChanged => $"Became leader of party {entry.Subject}",
            ActivityEventKind.TrainingStarted => $"Started training with {entry.Subject} for {_application.Config.Currency.Format(entry.Coins)} · {location}",
            ActivityEventKind.TrainingCompleted => $"Finished training with {entry.Subject} · {location}",
            ActivityEventKind.CraftingStarted => $"Started crafting {crafted} · {location}",
            ActivityEventKind.ItemCrafted => $"Crafted {entry.Quantity:N0} × {crafted} · {location}",
            ActivityEventKind.CraftingFailed => entry.Quantity == 1
                ? $"Failed to craft {crafted} · {location}"
                : $"Failed {entry.Quantity:N0} times to craft {crafted} · {location}",
            ActivityEventKind.CraftingMaterialLost => entry.Quantity == 1
                ? $"Lost the material crafting {crafted} · {location}"
                : $"Lost the material {entry.Quantity:N0} times crafting {crafted} · {location}",
            ActivityEventKind.InventoryFull => $"Stopped: can't carry anything else · {location}",
            _ => throw new ArgumentOutOfRangeException(nameof(entry), entry.Kind, "Unknown activity event.")
        };
    }

    private string DescribeRoll(RollResult roll)
    {
        var (label, comparison) = roll.Kind switch
        {
            RollKind.Collection => ("Gathering", ">"),
            RollKind.Hit => ("Hit", "≥"),
            RollKind.Evade => ("Evasion", ">"),
            RollKind.Critical => ("Critical", "≤"),
            RollKind.Counter => ("Counterattack", "≤"),
            RollKind.SkillProgression => ("Skill progress", "≤"),
            RollKind.AttributeProgression => ("Attribute progress", "≤"),
            RollKind.EncounterCheck => ("Encounter chance", "≤"),
            RollKind.EncounterSelection => ("Encounter selection", ""),
            RollKind.EncounterSource => ("Encounter source", "≤"),
            RollKind.EncounterCreatures => ("Encounter creatures", ""),
            RollKind.PowerAmount => ("Power", ""),
            RollKind.Initiative => ("Initiative", ""),
            RollKind.Cautious => ("Cautious stealth", ">"),
            RollKind.Training => ("Training test", ">"),
            RollKind.Discovery => ("Bestiary test", ">"),
            RollKind.Gossip => ("Gossip", ">"),
            RollKind.Construction => ("Construction test", ">"),
            RollKind.Crafting => ("Crafting", ">"),
            RollKind.PowerTest => ("Power test", "≥"),
            RollKind.PowerResistance => ("Power resistance", ">"),
            RollKind.EffectTest => ("Effect test", ">"),
            RollKind.LootDrop => ("Loot drop", "≤"),
            RollKind.BossCountdown => ("Victories before the boss", ""),
            _ => throw new ArgumentOutOfRangeException(nameof(roll), roll.Kind, "Unknown roll kind.")
        };

        var parts = new List<string> { label };
        if (roll.Kind != RollKind.Collection && !string.IsNullOrWhiteSpace(roll.Subject))
        {
            var subject = roll.Kind switch
            {
                RollKind.SkillProgression when Enum.TryParse<SkillType>(roll.Subject, out var skill) => HeroStatusLabels.Skill(skill),
                RollKind.AttributeProgression when Enum.TryParse<AttributeType>(roll.Subject, out var attribute) => HeroStatusLabels.Attribute(attribute),
                RollKind.PowerAmount or RollKind.PowerTest or RollKind.PowerResistance or RollKind.EffectTest => _application.Powers.All.FirstOrDefault(power => string.Equals(power.Id, roll.Subject, StringComparison.OrdinalIgnoreCase))?.Name ?? roll.Subject,
                _ => roll.Subject
            };
            parts.Add(subject);
        }

        if (roll.Actor is { Length: > 0 } actor)
        {
            parts.Add(roll.Target is { Length: > 0 } target ? $"{actor} → {target}" : actor);
        }
        else if (roll.Target is { Length: > 0 } targetOnly)
        {
            parts.Add($"Target {targetOnly}");
        }

        parts.Add(roll.Min == roll.Max ? $"Base {roll.Value:N0}" : $"Roll {roll.Value:N0} ({roll.Min:N0} to {roll.Max:N0})");
        if (roll.Total is { } total)
        {
            parts.Add($"Total {total:G}");
        }
        if (roll.Threshold is { } threshold)
        {
            parts.Add(comparison.Length > 0 ? $"Threshold {comparison} {threshold:G}" : $"Threshold {threshold:G}");
        }
        if (roll.Success is { } success)
        {
            parts.Add(success ? "Success" : "Failure");
        }

        return string.Join(" · ", parts);
    }

    private static string FormatTime(double playTimeSeconds)
    {
        var seconds = (long)playTimeSeconds;
        return $"{seconds / 3600:00}:{seconds / 60 % 60:00}:{seconds % 60:00}";
    }
}
