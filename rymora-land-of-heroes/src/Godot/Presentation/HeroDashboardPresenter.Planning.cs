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
    private Button _planDiscard = null!;
    private Button _planStop = null!;
    private Control _planPanel = null!;
    private Label _planSummary = null!;
    private RichTextLabel _planSteps = null!;
    private Label _activityTitle = null!;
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
        _planDiscard = GetNode<Button>("%PlanDiscard");
        _planStop = GetNode<Button>("%PlanStop");
        _planPanel = GetNode<Control>("%PlanPanel");
        _planSummary = GetNode<Label>("%PlanSummary");
        _planSteps = GetNode<RichTextLabel>("%PlanSteps");
        _activityTitle = GetNode<Label>("%ActivityTitle");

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
        _planUndo.Disabled = plan?.Steps.Count is not > 0;
        _planDiscard.Visible = !running;
        _planDiscard.Text = drafting ? "Descartar plano" : "Fechar plano";
        _planStop.Visible = running;
        _activityTitle.Text = drafting ? $"Local activities · {LocationName(preview)}" : "Local activities";
        if (plan is null)
        {
            _displayedPlan = null;
            return;
        }

        _planExecute.TooltipText = _planExecute.Disabled && plan.Steps.Count > 0
            ? $"A party precisa estar disponível em {LocationName(plan.Origin)}." : "";
        _planSummary.Text = plan.Status switch
        {
            PartyPlanStatus.Draft => $"Planejando em {LocationName(preview)}",
            PartyPlanStatus.Running => $"Executando plano · {plan.CompletedSteps + 1}/{plan.Steps.Count}",
            PartyPlanStatus.Completed => "Plano concluído",
            _ => "Plano interrompido"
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
                var marker = index < plan.CompletedSteps ? "✓ " : running && index == plan.CompletedSteps ? "› " : "";
                return $"{marker}{index + 1}. {DescribePlanStep(party, step, plan.PositionBefore(index))}";
            }));
            if (running)
            {
                _planSteps.ScrollToLine(plan.CompletedSteps);
            }
        }
    }

    private string DescribePlanStep(GameParty party, PartyPlanStep step, TilePosition position) => step.Action switch
    {
        PartyPlanAction.Travel => $"Travel to {LocationName(step.Destination!.Value)}{(step.Cautious ? " · cautious" : "")}",
        PartyPlanAction.Gather => $"{EnumLabels.Words(step.Gathering!.Value)} · {(step.IsUnlimited ? "until stopped" : $"{step.Amount} cycles")}{(step.Cautious ? " · cautious" : "")}{PlannedHero(party, step)}",
        PartyPlanAction.Tame => $"Tame an animal at {LocationName(position)}{(step.Cautious ? " · cautious" : "")}{PlannedHero(party, step)}",
        PartyPlanAction.TrainAnimal => $"Train the animal's {EnumLabels.Words(step.TargetId ?? "focus").ToLowerInvariant()} · {(step.IsUnlimited ? "until stopped" : $"{step.Amount} points")}{PlannedHero(party, step)}",
        PartyPlanAction.Explore => $"Explore {LocationName(position)} · {(step.IsUnlimited ? "until stopped" : $"{step.Amount} s")}",
        PartyPlanAction.Rest => $"Rest at {LocationName(position)} · {(step.IsUnlimited ? "until stopped" : $"{step.Amount} s")}",
        PartyPlanAction.Train => DescribePlannedTraining(step, position),
        PartyPlanAction.Craft => $"Craft {(step.Amount == int.MaxValue ? "as many as possible" : step.Amount.ToString())} · {CraftedName(step.Crafting!)}{PlannedHero(party, step)}",
        PartyPlanAction.Sell => $"Sell {step.Amount} × {PlannedSaleItemName(party, step)}",
        PartyPlanAction.Gossip => $"Gossip at {_application.World.GetTaverns(position).FirstOrDefault(tavern => tavern.Id == step.TargetId)?.Name ?? LocationName(position)}",
        PartyPlanAction.Loot => $"Collect ground loot at {LocationName(position)}",
        PartyPlanAction.Revive => $"Revive at the church in {LocationName(position)}",
        _ => step.Action.ToString()
    };

    private string DescribePlannedTraining(PartyPlanStep step, TilePosition position)
    {
        var master = _application.World.GetMasters(position).FirstOrDefault(entry => entry.Id == step.TargetId);
        return master?.FindTechnique(step.SubjectId!) is { } technique
            ? $"Train {TrainingLabels.Subject(technique, _application.Powers, _application.CombatValues)} with {master.Name}"
            : $"Train at {LocationName(position)}";
    }

    private static string PlannedHero(GameParty party, PartyPlanStep step) =>
        party.Members.FirstOrDefault(hero => hero.Id == step.HeroId) is { } hero ? $" · {hero.Name}" : "";

    private static string PlannedSaleItemName(GameParty party, PartyPlanStep step) =>
        party.Members.FirstOrDefault(hero => hero.Id == step.TargetId)?.Inventory.GetItem(step.SubjectId!, step.ItemLevel) is { } item
            ? ItemName(item) : step.SubjectId!;

    /// <summary>Asks for the step's amount; <paramref name="chosen"/> receives the finished step (by default it joins the draft plan).</summary>
    private void ConfigurePlanAmount(PartyPlanStep step, AmountPrompt prompt, Action<PartyPlanStep>? chosen = null)
    {
        _stepToConfigure = step;
        _amountChosen = chosen ?? AddPlanStep;
        _planAmountDialog.Title = prompt.Title;
        _planAmountLabel.Text = $"{prompt.Units} · optional, empty means until stopped";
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

    private bool StartTravel(GameParty party, TilePosition destination) => party.Plan?.Status == PartyPlanStatus.Draft
        ? _application.AddPlanStep(party.Id, new PartyPlanStep(PartyPlanAction.Travel, destination, Cautious: _cautious.ButtonPressed))
        : _application.StartTravelActivity(party.Id, destination, _cautious.ButtonPressed);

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
