using System;
using Godot;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Party;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

/// <summary>Asks how much of a stack a hero sells, now or in a plan, and shows what the sale is worth with the stack as it is.</summary>
internal sealed partial class SaleDialog : ConfirmationDialog
{
    private readonly SaleAmountFields _amount = new();
    private readonly Label _preview = new() { ThemeTypeVariation = "SecondaryLabel" };
    private GameApplication? _application;
    private Item? _item;
    private PartyPlanStep? _sale;
    private Action<PartyPlanStep>? _chosen;

    public SaleDialog()
    {
        Exclusive = true;
        Unresizable = true;
        var rows = new VBoxContainer();
        rows.AddThemeConstantOverride("separation", 10);
        rows.AddChild(_amount);
        rows.AddChild(_preview);
        AddChild(rows);
        _amount.Changed += ShowPreview;
        Confirmed += () => _chosen!(_amount.Apply(_sale!));
    }

    internal void Open(GameApplication application, Creature seller, Item item, bool planning, Action<PartyPlanStep> chosen)
    {
        _application = application;
        _item = item;
        _chosen = chosen;
        _sale = new PartyPlanStep(PartyPlanAction.Sell, Amount: item.Quantity, TargetId: seller.Id, SubjectId: item.Key, ItemLevel: item.Level,
            Sale: SaleMode.All);
        Title = $"Sell {HeroDashboardPresenter.ItemName(item)} · {seller.Name}";
        OkButtonText = planning ? "Add sale" : "Sell";
        _amount.Write(_sale);
        PopupCentered(new Vector2I(420, 130));
    }

    private void ShowPreview()
    {
        if (_application is null || _item is null || _sale is null)
        {
            return;
        }

        var units = _amount.Apply(_sale).UnitsToSell(_item.Quantity);
        var price = CoinLabels.Format(_application.Pricing.GetPrice(_item, units), _application.Config.Currency);
        _preview.Text = $"{units:N0} of {_item.Quantity:N0} units now · {price}";
    }
}
