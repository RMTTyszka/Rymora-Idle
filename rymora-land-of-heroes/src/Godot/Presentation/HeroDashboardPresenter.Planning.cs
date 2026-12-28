using System;
using System.Linq;
using Godot;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Party;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

public partial class HeroDashboardPresenter
{
    private Button _planStart = null!;
    private Button _planExecute = null!;
    private Button _planUndo = null!;
    private Button _planEmptyBackpack = null!;
    private Button _planDiscard = null!;
    private Button _planStop = null!;
    private Control _planPanel = null!;
    private Label _planSummary = null!;
    private RichTextLabel _planSteps = null!;
    private Label _activityTitle = null!;
    private StepLabels _stepLabels = null!;
    private readonly SaleDialog _saleDialog = new();
    private readonly EmptyBackpackDialog _emptyBackpackDialog = new();
    private PartyPlan? _displayedPlan;
    private ConfirmationDialog _planAmountDialog = null!;
    private LineEdit _planAmount = null!;
    private Label _planAmountLabel = null!;
    private PartyPlanStep? _stepToConfigure;

    /// <summary>The optional quantity asked for a gathering, rest or exploration step.</summary>
    private readonly record struct AmountPrompt(string Title, string Units);

    private static readonly AmountPrompt RestPrompt = new("Rest", "Duration (seconds)");
    private static readonly AmountPrompt ExplorePrompt = new("Explore", "Duration (seconds)");

    private static AmountPrompt GatherPrompt(string title) => new(title, "Cycles");

    private Action<PartyPlanStep> _amountChosen = null!;

    private void ConfigurePlanning()
    {
        _planStart = GetNode<Button>("%PlanStart");
        _planExecute = GetNode<Button>("%PlanExecute");
        _planUndo = GetNode<Button>("%PlanUndo");
        _planEmptyBackpack = GetNode<Button>("%PlanEmptyBackpack");
        _planDiscard = GetNode<Button>("%PlanDiscard");
        _planStop = GetNode<Button>("%PlanStop");
        _planPanel = GetNode<Control>("%PlanPanel");
        _planSummary = GetNode<Label>("%PlanSummary");
        _planSteps = GetNode<RichTextLabel>("%PlanSteps");
        _activityTitle = GetNode<Label>("%ActivityTitle");

        AddChild(_saleDialog);
        AddChild(_emptyBackpackDialog);
        _planEmptyBackpack.Pressed += () => _emptyBackpackDialog.PopupCentered();
        _emptyBackpackDialog.StepRequested += conditions => AddPlanStep(new PartyPlanStep(PartyPlanAction.EmptyBackpack, Discards: conditions));
        _planStart.Pressed += () => StartActivity(_application.BeginPlan);
        _planExecute.Pressed += () => StartActivity(_application.ExecutePlan);
        _planUndo.Pressed += () => RunPartyCommand(_application.UndoPlanStep);
        _planDiscard.Pressed += () => RunPartyCommand(_application.DiscardPlan);
        _planStop.Pressed += () => RunPartyCommand(_application.StopPlan);

        _planAmountDialog = new ConfirmationDialog { Exclusive = true, OkButtonText = "Add" };
        var rows = new VBoxContainer();
        _planAmountLabel = new Label();
        _planAmount = new LineEdit { PlaceholderText = "No limit", MaxLength = 9, CustomMinimumSize = new Vector2(240, 36) };
        _planAmount.TextChanged += text =>
        {
            var digits = new string(text.Where(char.IsAsciiDigit).ToArray());
            if (digits != text)
            {
                _planAmount.Text = digits;
                _planAmount.CaretColumn = digits.Length;
            }
        };
        rows.AddChild(_planAmountLabel);
        rows.AddChild(_planAmount);
        _planAmountDialog.AddChild(rows);
        _amountChosen = AddPlanStep;
        _planAmountDialog.Confirmed += () =>
        {
            if (_stepToConfigure is { } step)
            {
                _amountChosen(step with { Amount = int.TryParse(_planAmount.Text, out var amount) ? Math.Max(0, amount) : 0 });
            }
        };
        AddChild(_planAmountDialog);
    }

    private void SyncPlan(GameParty party, TilePosition preview)
    {
        var plan = party.Plan;
        var drafting = plan?.Status == PartyPlanStatus.Draft;
        var running = plan?.Status == PartyPlanStatus.Running;
        _planStart.Visible = !drafting && !running && party.IsAlive;
        _planPanel.Visible = plan is not null;
        _planExecute.Visible = drafting;
        _planExecute.Disabled = !_application.CanExecutePlan(party.Id);
        _planUndo.Visible = drafting;
        _planEmptyBackpack.Visible = drafting;
        _planUndo.Disabled = plan?.Steps.Count is not > 0;
        _planDiscard.Visible = !running;
        _planDiscard.Text = drafting ? "Discard plan" : "Close plan";
        _planStop.Visible = running;
        _activityTitle.Text = drafting ? $"Local activities · {LocationName(preview)}" : "Local activities";
        if (plan is null)
        {
            _displayedPlan = null;
            return;
        }

        _planExecute.TooltipText = _planExecute.Disabled && plan.Steps.Count > 0
            ? $"The party must be free at {LocationName(plan.Origin)}." : "";
        _planSummary.Text = plan.Status switch
        {
            PartyPlanStatus.Draft => $"Planning at {LocationName(preview)}",
            PartyPlanStatus.Running => $"Running plan · {plan.CompletedSteps + 1}/{plan.Steps.Count}",
            PartyPlanStatus.Completed => "Plan completed",
            _ => "Plan interrupted"
        };
        if (plan.Message is { } message)
        {
            _planSummary.Text += $"\n{message}";
        }

        if (!ReferenceEquals(_displayedPlan, plan))
        {
            _displayedPlan = plan;
            _planSteps.Visible = plan.Steps.Count > 0;
            _planSteps.CustomMinimumSize = new Vector2(0, Math.Clamp(plan.Steps.Count, 1, 5) * 26);
            _planSteps.Text = string.Join("\n", plan.Steps.Select((step, index) =>
            {
                var marker = plan.WasSkipped(index) ? "– " : index < plan.CompletedSteps ? "✓ " : running && index == plan.CompletedSteps ? "› " : "";
                return $"{marker}{index + 1}. {_stepLabels.Describe(party, step, plan.PositionBefore(index))}{(plan.WasSkipped(index) ? " · skipped" : "")}";
            }));
            if (running)
            {
                _planSteps.ScrollToLine(plan.CompletedSteps);
            }
        }
    }

    /// <summary>Asks for the step's amount; <paramref name="chosen"/> receives the finished step (by default it joins the draft plan).</summary>
    private void ConfigurePlanAmount(PartyPlanStep step, AmountPrompt prompt, Action<PartyPlanStep>? chosen = null)
    {
        _stepToConfigure = step;
        _amountChosen = chosen ?? AddPlanStep;
        _planAmountDialog.Title = prompt.Title;
        _planAmountLabel.Text = $"{prompt.Units} · optional, empty means no limit";
        _planAmount.Text = "";
        _planAmountDialog.PopupCentered();
        _planAmount.GrabFocus();
    }

    private void AddPlanStep(PartyPlanStep step)
    {
        if (_application.Parties.Selected is { } party)
        {
            _application.AddPlanStep(party.Id, step);
            Sync();
        }
    }

    /// <summary>Asks how much of the stack to sell; <paramref name="chosen"/> receives the Sell step.</summary>
    private void ChooseSaleAmount(SaleItem sale, Action<PartyPlanStep> chosen) => _saleDialog.Open(_application, sale.Seller, sale.Item,
        _application.Parties.Selected?.Plan?.Status == PartyPlanStatus.Draft, chosen);

    private bool StartTravel(GameParty party, TilePosition destination) => party.Plan?.Status == PartyPlanStatus.Draft
        ? _application.AddPlanStep(party.Id, TravelStep(destination))
        : _application.StartTravelActivity(party.Id, destination, _cautious.ButtonPressed, Rides());

    /// <summary>A trip to <paramref name="destination"/> with the travel options the player has on.</summary>
    private PartyPlanStep TravelStep(TilePosition destination) =>
        new(PartyPlanAction.Travel, destination, Cautious: _cautious.ButtonPressed, Mounted: Rides());

    /// <summary>The party rides only when the option is shown, that is when one of its heroes has a mount.</summary>
    private bool Rides() => _mounted.Visible && _mounted.ButtonPressed;

    private void StartPlannableActivity(PartyPlanStep step, Func<string, bool> start)
    {
        if (_application.Parties.Selected?.Plan?.Status == PartyPlanStatus.Draft)
        {
            AddPlanStep(step);
        }
        else
        {
            StartActivity(start);
        }
    }

    private void StartPlannableActivity(PartyPlanStep step, Func<string, bool> start, AmountPrompt prompt)
    {
        if (_application.Parties.Selected?.Plan?.Status == PartyPlanStatus.Draft)
        {
            ConfigurePlanAmount(step, prompt);
        }
        else
        {
            StartActivity(start);
        }
    }
}
