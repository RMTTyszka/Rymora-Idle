using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Party;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

/// <summary>The Animal Taming rows of the activity list: taming, training and releasing the party's animal, and releasing mounts.</summary>
public partial class HeroDashboardPresenter
{
    private readonly List<Button> _animalButtons = new();
    private ConfirmationDialog? _releaseDialog;
    private Func<string, bool> _release = _ => false;

    /// <summary>What the animal and mount rows show, so the list is built again when it changes.</summary>
    private static string DescribeAnimal(GameParty party) =>
        (party.Animal is { } animal ? $"{party.AnimalOwner?.Id}:{animal.Creature.Name}:{animal.Level}:{animal.Focus?.Id}:{animal.TrainingProgress}" : string.Empty)
        + string.Concat(party.Members.Select(hero => $"|{hero.Mount?.Id}"));

    private static readonly AmountPrompt TrainAnimalPrompt = new("Animal training", "Points");

    private void AddAnimalActivities(GameParty party, TilePosition position, bool drafting)
    {
        _animalButtons.Clear();
        var animal = party.Animal;
        if (_application.IsTamingAvailableAt(position))
        {
            var detail = $"Animal level {_application.GetTamedAnimalLevel(position)}";
            var (button, _, _) = AddRow(_activityList, "Animal taming", detail, drafting ? "Add tame" : "Tame");
            button.Pressed += () => ChooseTamer(party, heroId => StartPlannableActivity(
                new PartyPlanStep(PartyPlanAction.Tame, Cautious: _cautious.ButtonPressed, HeroId: heroId),
                id => _application.StartTamingActivity(id, heroId, _cautious.ButtonPressed)));
            _animalButtons.Add(button);
        }

        if (!drafting)
        {
            AddMountRows(party);
        }

        if (animal is null || party.AnimalOwner is not { } owner)
        {
            return;
        }

        var summary = $"{animal.Creature.Name} · {EnumLabels.SexOf(animal.Creature)} · Level {animal.Level}";
        if (_application.CanTrainAt(position))
        {
            var atHighestLevel = _application.IsAtHighestLevel(animal);
            var (train, _, _) = AddRow(_activityList, "Animal training", atHighestLevel ? $"{summary} · Highest level" : DescribeTraining(animal, summary),
                drafting ? "Add training" : "Train");
            train.SetMeta("blocked", atHighestLevel);
            train.Pressed += () => ChooseFocus(animal, focus => StartPlannableActivity(
                new PartyPlanStep(PartyPlanAction.TrainAnimal, TargetId: focus.Id, HeroId: owner.Id),
                id => _application.StartAnimalTrainingActivity(id, owner.Id, focus), TrainAnimalPrompt));
            _animalButtons.Add(train);
        }

        if (drafting)
        {
            return;
        }

        var (release, _, _) = AddRow(_activityList, "Animal", summary, "Release");
        release.Pressed += () => ConfirmRelease("Release animal", $"Release {animal.Creature.Name}? It leaves for good.", id => _application.ReleaseAnimal(id, owner.Id));
        _animalButtons.Add(release);
    }

    /// <summary>One row for each hero's mount, with what riding it gives and the way to let it go.</summary>
    private void AddMountRows(GameParty party)
    {
        foreach (var owner in party.Members.Where(hero => hero.Mount is not null))
        {
            var mount = owner.Mount!;
            var speed = _application.MountTraitsOf(mount) is { } traits ? $" · +{traits.SpeedPercent:0.#}% travel speed" : string.Empty;
            var (release, _, _) = AddRow(_activityList, "Mount", $"{mount.Name} · {EnumLabels.SexOf(mount)} · {owner.Name}{speed}", "Release");
            release.Pressed += () => ConfirmRelease("Release mount", $"Release {mount.Name}? It leaves for good, with everything it carries.", id => _application.ReleaseMount(id, owner.Id));
            _animalButtons.Add(release);
        }
    }

    private void SyncAnimalButtons(bool canChoose)
    {
        foreach (var button in _animalButtons)
        {
            button.Disabled = !canChoose || button.GetMeta("blocked", false).AsBool();
        }
    }

    /// <summary>The animal, and the bar of what its training works on.</summary>
    private string DescribeTraining(TamedAnimal animal, string summary) => animal.Focus is { } focus
        ? $"{summary} · {EnumLabels.Words(focus.Id)} {animal.TrainingProgress}/{_application.GetAnimalTrainingGoal(animal.Creature, focus)}"
        : summary;

    /// <summary>Asks which skill or attribute of the animal its training works on.</summary>
    private void ChooseFocus(TamedAnimal animal, Action<AnimalFocus> chosen)
    {
        var choices = AnimalFocus.All.Select(focus => new PickerChoice(focus.Id, EnumLabels.Words(focus.Id),
            $"Level {_application.GetAnimalTrainingLevel(animal.Creature, focus)} · {focus.StatOf(animal.Creature).Points:0.#} points")).ToArray();
        _heroPicker.Open("Animal training: choose what to train", choices, animal.Focus?.Id, id =>
        {
            if (AnimalFocus.TryParse(id, out var focus))
            {
                chosen(focus);
            }
        });
    }

    /// <summary>Asks which living hero tries to tame; a party with a single living hero needs no question.</summary>
    private void ChooseTamer(GameParty party, Action<string> chosen)
    {
        var heroes = party.Members.Where(hero => hero.IsAlive)
            .Select(hero => new PickerChoice(hero.Id, hero.Name, $"Level {hero.Level}")).ToArray();
        _heroPicker.OpenUnlessSingle("Animal taming: choose hero", heroes, heroId => chosen(heroId!));
    }

    /// <summary>Asks <paramref name="question"/> before letting a creature go for good; <paramref name="release"/> lets it go for the selected party.</summary>
    private void ConfirmRelease(string title, string question, Func<string, bool> release)
    {
        if (_releaseDialog is null)
        {
            _releaseDialog = new ConfirmationDialog { Exclusive = true, OkButtonText = "Release" };
            _releaseDialog.Confirmed += () => StartActivity(_release);
            AddChild(_releaseDialog);
        }

        _release = release;
        _releaseDialog.Title = title;
        _releaseDialog.DialogText = question;
        _releaseDialog.PopupCentered();
    }
}
