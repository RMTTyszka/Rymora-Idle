using System;
using Godot;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Party;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

/// <summary>Asks how much of a stack a hero or mount deposits in the house, now or in a plan (the same amounts as a sale).</summary>
internal sealed partial class DepositDialog : ConfirmationDialog
{
    private readonly SaleAmountFields _amount = new("Deposit");
    private readonly Label _preview = new() { ThemeTypeVariation = "SecondaryLabel" };
    private Item? _item;
    private string _destination = string.Empty;
    private PartyPlanStep? _deposit;
    private Action<PartyPlanStep>? _chosen;

    public DepositDialog()
    {
        Exclusive = true;
        Unresizable = true;
        var rows = new VBoxContainer();
        rows.AddThemeConstantOverride("separation", 10);
        rows.AddChild(_amount);
        rows.AddChild(_preview);
        AddChild(rows);
        _amount.Changed += ShowPreview;
        Confirmed += () => _chosen!(_amount.Apply(_deposit!));
    }

    /// <param name="destination">Where the units go, as a Deposit step names it: <see cref="GameApplication.StorageDestination"/>, furniture, garden or a house part.</param>
    /// <param name="destinationLabel">The destination as the player reads it.</param>
    internal void Open(Creature giver, Item item, string destination, string destinationLabel, bool planning, Action<PartyPlanStep> chosen)
    {
        _item = item;
        _chosen = chosen;
        _deposit = new PartyPlanStep(PartyPlanAction.Deposit, Amount: item.Quantity, TargetId: destination, SubjectId: item.Key, ItemLevel: item.Level,
            HeroId: giver.Id, Sale: SaleMode.All);
        Title = $"Deposit {HeroDashboardPresenter.ItemName(item)} · {giver.Name}";
        OkButtonText = planning ? "Add deposit" : "Deposit";
        _destination = destinationLabel;
        _amount.Write(_deposit);
        PopupCentered(new Vector2I(440, 130));
    }

    private void ShowPreview()
    {
        if (_item is null || _deposit is null)
        {
            return;
        }

        var units = _amount.Apply(_deposit).UnitsToSell(_item.Quantity);
        _preview.Text = $"{units:N0} of {_item.Quantity:N0} units · {_destination}";
    }
}
