using System;
using Godot;
using RymoraLandOfHeroes.Core.Party;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

/// <summary>How much of a stack to sell or deposit: all of it, a number of units, or whatever goes above the units to keep.</summary>
internal sealed partial class SaleAmountFields : HBoxContainer
{
    private const int MostUnits = 999_999_999;

    private readonly OptionButton _mode = new() { SizeFlagsHorizontal = SizeFlags.ExpandFill };
    private readonly SpinBox _units = new()
    {
        MinValue = 1, MaxValue = MostUnits, Rounded = true, UpdateOnTextChanged = true, CustomMinimumSize = new Vector2(140, 0)
    };

    internal event Action? Changed;

    public SaleAmountFields(string verb = "Sell")
    {
        AddThemeConstantOverride("separation", 12);
        _mode.AddItem("", (int)SaleMode.All);
        _mode.AddItem("", (int)SaleMode.Units);
        _mode.AddItem("", (int)SaleMode.KeepUnits);
        SetVerb(verb);
        _mode.ItemSelected += _ => OnChanged();
        _units.ValueChanged += _ => OnChanged();
        AddChild(_mode);
        AddChild(_units);
        OnChanged();
    }

    /// <summary>Names what the amount is for: "Sell" or "Deposit".</summary>
    internal void SetVerb(string verb)
    {
        _mode.SetItemText(_mode.GetItemIndex((int)SaleMode.All), $"{verb} all");
        _mode.SetItemText(_mode.GetItemIndex((int)SaleMode.Units), $"{verb} units");
        _mode.SetItemText(_mode.GetItemIndex((int)SaleMode.KeepUnits), $"{verb} until keeping");
    }

    private SaleMode Mode => (SaleMode)_mode.GetSelectedId();

    internal void Write(PartyPlanStep sale)
    {
        _mode.Select(_mode.GetItemIndex((int)sale.Sale));
        _units.Value = Math.Max(1, sale.Amount);
        OnChanged();
    }

    /// <summary>The Sell or Deposit step <paramref name="sale"/> with the amount shown here.</summary>
    internal PartyPlanStep Apply(PartyPlanStep sale) => sale with { Sale = Mode, Amount = Mode == SaleMode.All ? 0 : (int)_units.Value };

    private void OnChanged()
    {
        _units.Visible = Mode != SaleMode.All;
        Changed?.Invoke();
    }
}
