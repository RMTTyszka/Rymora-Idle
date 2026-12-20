using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Party;
using RymoraLandOfHeroes.Core.Training;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

/// <summary>
/// Lists the masters of the selected group's location and lets the group pay for the hero it picks to learn their techniques.
/// </summary>
public partial class HeroMastersPresenter : PanelContainer
{
    internal event Action? Closed;

    private readonly List<TechniqueRow> _techniqueRows = new();
    private GameApplication _application = null!;
    private Func<TilePosition, string> _locationName = null!;
    private GameParty? _party;
    private string? _heroId;
    private Label _title = null!;
    private Button _hero = null!;
    private readonly PickerModal _heroPicker = new();
    private Label _trainee = null!;
    private Label _coins = null!;
    private PanelContainer _training = null!;
    private Label _trainingTitle = null!;
    private Label _trainingDetail = null!;
    private ProgressBar _trainingBar = null!;
    private VBoxContainer _list = null!;

    internal void Bind(GameApplication application, Func<TilePosition, string> locationName)
    {
        _application = application;
        _locationName = locationName;
        _title = GetNode<Label>("%MastersTitle");
        _hero = GetNode<Button>("%MastersHero");
        _hero.Pressed += OpenHeroPicker;
        AddChild(_heroPicker);
        _trainee = GetNode<Label>("%MastersTrainee");
        _coins = GetNode<Label>("%MastersCoins");
        _training = GetNode<PanelContainer>("%MastersTraining");
        _trainingTitle = GetNode<Label>("%MastersTrainingTitle");
        _trainingDetail = GetNode<Label>("%MastersTrainingDetail");
        _trainingBar = GetNode<ProgressBar>("%MastersTrainingBar");
        _list = GetNode<VBoxContainer>("%MastersList");
        GetNode<Button>("%MastersBack").Pressed += Close;
    }

    internal void Open()
    {
        _party = _application.Parties.Selected;
        SelectInitialHero();
        BuildMasters();
        Show();
        Sync();
    }

    internal void Sync()
    {
        if (!Visible || _party is not { } party)
        {
            return;
        }

        _hero.Disabled = party.IsTraining;
        _hero.Text = SelectedHero(party) is { } trainee ? $"Trainee: {trainee.Name}" : "Choose trainee";
        _trainee.Text = TraineeText(party);
        _coins.Text = CoinLabels.Format(party.Coins, _application.Config.Currency);
        var planning = party.Plan?.Status == PartyPlanStatus.Draft;
        if (planning)
            _training.Hide();
        else
            SyncTraining(party);
        foreach (var (masterId, technique, button) in _techniqueRows)
        {
            if (planning)
            {
                var learned = SelectedHero(party) is { } hero && technique.IsKnownBy(hero.Knowledge);
                var queued = party.Plan!.Steps.Any(step => step.Action == PartyPlanAction.Train
                    && step.HeroId == _heroId && step.TargetId == masterId && step.SubjectId == technique.Id);
                button.Disabled = learned || queued;
                button.Text = learned ? "Learned" : queued ? "Added to plan" : "Add training";
                continue;
            }
            var availability = _application.GetTrainingAvailability(party.Id, _heroId ?? string.Empty, masterId, technique.Id);
            button.Disabled = availability != TrainingAvailability.Available || party.Plan?.Status == PartyPlanStatus.Running;
            button.Text = availability switch
            {
                TrainingAvailability.AlreadyKnown => "Learned",
                TrainingAvailability.PowerKnownByOtherHero => PowerHolderText(technique),
                TrainingAvailability.MasterBusy => "Master busy",
                TrainingAvailability.NotEnoughCoins => "Not enough coins",
                TrainingAvailability.PartyBusy => "Party busy",
                _ => "Train"
            };
        }
    }

    private string PowerHolderText(TechniqueDefinition technique) =>
        technique.PowerId is { } powerId && _application.FindPowerHolder(powerId) is { } holder
            ? $"Learned by {holder.Name}"
            : "Learned";

    private Creature? SelectedHero(GameParty party) => party.Members.FirstOrDefault(member => member.Id == _heroId);

    private void SelectInitialHero()
    {
        if (_party is not { } party)
        {
            return;
        }

        var lessonHeroId = party.ActionQueue.Current?.Request.Lesson?.HeroId;
        var selected = party.Members.FirstOrDefault(member => member.Id == lessonHeroId)
            ?? SelectedHero(party) ?? party.Leader ?? party.Members.FirstOrDefault();
        _heroId = selected?.Id;
    }

    private void OpenHeroPicker()
    {
        if (_party is not { } party)
        {
            return;
        }

        var choices = party.Members.Select(member => new PickerChoice(member.Id, member.Name, $"Level {member.Level}")).ToArray();
        _heroPicker.Open("Choose trainee", choices, _heroId, id =>
        {
            _heroId = id;
            Sync();
        });
    }

    private string TraineeText(GameParty party)
    {
        var progress = (int)Math.Round(_application.GetTrainingAverageProgress(party.Id, _heroId ?? string.Empty));
        return $"{progress} progress per Lore test, on average";
    }

    private void SyncTraining(GameParty party)
    {
        var lesson = party.ActionQueue.Current?.Request.Lesson;
        _training.Visible = lesson is not null;
        if (lesson is null || party.ActionQueue.Current is not { } action)
        {
            return;
        }

        var subject = TrainingLabels.Subject(lesson.Technique, _application.Powers, _application.CombatValues);
        _trainingTitle.Text = $"Training · {TrainingLabels.Kind(lesson.Technique.Kind)} {subject}";
        var nextTest = action.Request.TimeToExecute - action.CurrentTime;
        _trainingDetail.Text = $"With {lesson.MasterName}  ·  {TrainingLabels.Progress(action)}  ·  "
            + $"next test in {TrainingLabels.Duration(nextTest)}  ·  training can't be interrupted";
        _trainingBar.MaxValue = action.Request.LimitCount ?? 1;
        _trainingBar.Value = action.ExecutedCount;
    }

    private void BuildMasters()
    {
        foreach (var child in _list.GetChildren())
        {
            _list.RemoveChild(child);
            child.QueueFree();
        }
        _techniqueRows.Clear();
        if (_party is not { } party)
        {
            return;
        }

        var position = _application.GetActivityPosition(party.Id);
        _title.Text = $"Masters · {_locationName(position)}";
        foreach (var master in DisplayOrder.ByName(_application.World.GetMasters(position), master => master.Name))
        {
            _list.AddChild(BuildMaster(master));
        }
    }

    private PanelContainer BuildMaster(MasterDefinition master)
    {
        var panel = new PanelContainer();
        var rows = new VBoxContainer();
        rows.AddThemeConstantOverride("separation", 8);
        panel.AddChild(rows);
        rows.AddChild(new Label { Text = master.Name, ThemeTypeVariation = "SectionTitle" });
        if (master.Techniques.Count == 0)
        {
            rows.AddChild(new Label { Text = "This master doesn't teach any power yet.", ThemeTypeVariation = "SecondaryLabel" });
            return panel;
        }

        var techniques = master.Techniques
            .OrderBy(technique => technique.Kind)
            .ThenBy(technique => TrainingLabels.Subject(technique, _application.Powers, _application.CombatValues), DisplayOrder.NameComparer);
        foreach (var technique in techniques)
        {
            rows.AddChild(BuildTechnique(master, technique));
        }
        return panel;
    }

    private PanelContainer BuildTechnique(MasterDefinition master, TechniqueDefinition technique)
    {
        var panel = new PanelContainer { ThemeTypeVariation = "ActivityRow" };
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);
        var labels = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        labels.AddChild(new Label
        {
            Text = $"{TrainingLabels.Kind(technique.Kind)}  ·  {TrainingLabels.Subject(technique, _application.Powers, _application.CombatValues)}"
        });
        var training = _application.Config.Training;
        labels.AddChild(new Label
        {
            Text = $"{CoinLabels.Format(technique.Price, _application.Config.Currency)}  ·  {training.RequiredProgress} progress  ·  "
                + $"test every {TrainingLabels.Duration(training.GetTestSeconds(technique.TrainingSeconds))}",
            ThemeTypeVariation = "SecondaryLabel"
        });
        var button = new Button { Text = "Train", CustomMinimumSize = new Vector2(170, 36), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        button.Pressed += () => StartTraining(master.Id, technique.Id);
        row.AddChild(labels);
        row.AddChild(button);
        panel.AddChild(row);
        _techniqueRows.Add(new TechniqueRow(master.Id, technique, button));
        return panel;
    }

    private void StartTraining(string masterId, string techniqueId)
    {
        if (_party is not { } party)
        {
            return;
        }

        if (party.Plan?.Status == PartyPlanStatus.Draft)
        {
            if (_application.AddPlanStep(party.Id, new PartyPlanStep(PartyPlanAction.Train, TargetId: masterId, SubjectId: techniqueId, HeroId: _heroId)))
                Close();
        }
        else if (_application.StartTraining(party.Id, _heroId ?? string.Empty, masterId, techniqueId))
        {
            Sync();
        }
    }

    private void Close()
    {
        Hide();
        Closed?.Invoke();
    }

    private sealed record TechniqueRow(string MasterId, TechniqueDefinition Technique, Button Button);
}
