using System;
using Godot;
using RymoraLandOfHeroes.Core.Party;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

/// <summary>How much of a stack to sell: all of it, a number of units, or whatever goes above the units to keep.</summary>
internal sealed partial class SaleAmountFields : HBoxContainer
{
    private const int MostUnits = 999_999_999;

    private readonly OptionButton _mode = new() { SizeFlagsHorizontal = SizeFlags.ExpandFill };
    private readonly SpinBox _units = new()
    {
        MinValue = 1, MaxValue = MostUnits, Rounded = true, UpdateOnTextChanged = true, CustomMinimumSize = new Vector2(140, 0)
    };

    internal event Action? Changed;

    public SaleAmountFields()
    {
        AddThemeConstantOverride("separation", 12);
        _mode.AddItem("Sell all", (int)SaleMode.All);
        _mode.AddItem("Sell units", (int)SaleMode.Units);
        _mode.AddItem("Sell until keeping", (int)SaleMode.KeepUnits);
        _mode.ItemSelected += _ => OnChanged();
        _units.ValueChanged += _ => OnChanged();
        AddChild(_mode);
        AddChild(_units);
        OnChanged();
    }

    private SaleMode Mode => (SaleMode)_mode.GetSelectedId();

    internal void Write(PartyPlanStep sale)
    {
        _mode.Select(_mode.GetItemIndex((int)sale.Sale));
        _units.Value = Math.Max(1, sale.Amount);
        OnChanged();
    }

    /// <summary>The Sell step <paramref name="sale"/> with the amount shown here.</summary>
    internal PartyPlanStep Apply(PartyPlanStep sale) => sale with { Sale = Mode, Amount = Mode == SaleMode.All ? 0 : (int)_units.Value };

    private void OnChanged()
    {
        _units.Visible = Mode != SaleMode.All;
        Changed?.Invoke();
    }
}
