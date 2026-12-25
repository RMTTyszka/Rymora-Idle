using System.Collections.Generic;
using System.Linq;
using Godot;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Party;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

/// <summary>The Animal Taming rows of the activity list: taming, training and releasing the party's animal.</summary>
public partial class HeroDashboardPresenter
{
    private readonly List<Button> _animalButtons = new();
    private ConfirmationDialog? _releaseDialog;
    private string _releaseOwnerId = string.Empty;

    /// <summary>What the animal rows show, so the list is built again when it changes.</summary>
    private static string DescribeAnimal(GameParty party) =>
        party.Animal is { } animal ? $"{party.AnimalOwner?.Id}:{animal.Creature.Name}:{animal.Level}" : string.Empty;

    private void AddAnimalActivities(GameParty party, TilePosition position, bool drafting)
    {
        _animalButtons.Clear();
        if (drafting)
        {
            return;
        }

        var animal = party.Animal;
        if (_application.IsTamingAvailableAt(position))
        {
            var detail = animal is null ? $"Animal level {_application.GetTamedAnimalLevel(position)}" : "Release your animal to tame another";
            var (button, _, _) = AddRow(_activityList, "Animal taming", detail, "Tame");
            button.Pressed += () => ChooseTamer(party);
            button.SetMeta("blocked", animal is not null);
            _animalButtons.Add(button);
        }

        if (animal is null || party.AnimalOwner is not { } owner)
        {
            return;
        }

        var atHighestLevel = animal.Level >= _application.Config.Animals.MaxLevel;
        var summary = $"{animal.Creature.Name} · Level {animal.Level}";
        var (train, _, _) = AddRow(_activityList, "Animal training", atHighestLevel ? $"{summary} · Highest level" : summary, "Train");
        train.Pressed += () => StartActivity(id => _application.StartAnimalTrainingActivity(id, owner.Id));
        train.SetMeta("blocked", atHighestLevel);
        _animalButtons.Add(train);
        var (release, _, _) = AddRow(_activityList, "Animal", summary, "Release");
        release.Pressed += () => ConfirmRelease(owner);
        _animalButtons.Add(release);
    }

    private void SyncAnimalButtons(bool canChoose)
    {
        foreach (var button in _animalButtons)
        {
            button.Disabled = !canChoose || button.GetMeta("blocked", false).AsBool();
        }
    }

    private void ChooseTamer(GameParty party)
    {
        var heroes = party.Members.Where(hero => hero.IsAlive)
            .Select(hero => new PickerChoice(hero.Id, hero.Name, $"Level {hero.Level}")).ToArray();
        _heroPicker.OpenUnlessSingle("Animal taming: choose hero", heroes,
            heroId => StartActivity(id => _application.StartTamingActivity(id, heroId!, _cautious.ButtonPressed)));
    }

    private void ConfirmRelease(Creature owner)
    {
        if (_releaseDialog is null)
        {
            _releaseDialog = new ConfirmationDialog { Exclusive = true, OkButtonText = "Release", Title = "Release animal" };
            _releaseDialog.Confirmed += () => StartActivity(id => _application.ReleaseAnimal(id, _releaseOwnerId));
            AddChild(_releaseDialog);
        }

        _releaseOwnerId = owner.Id;
        _releaseDialog.DialogText = $"Release {owner.Companion?.Creature.Name}? It leaves for good.";
        _releaseDialog.PopupCentered();
    }
}
