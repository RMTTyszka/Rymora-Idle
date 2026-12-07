using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using RymoraLandOfHeroes.Core.Application;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Crafting;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.Party;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

/// <summary>
/// Lists the equipment the selected group can craft at the forge of its location, grouped by material, and lets the
/// group's leader craft them from the materials the group carries.
/// </summary>
public partial class HeroForgePresenter : PanelContainer
{
    internal event Action? Closed;

    private readonly List<MaterialSection> _sections = new();
    private readonly List<RecipeRow> _recipeRows = new();
    private GameApplication _application = null!;
    private Func<TilePosition, string> _locationName = null!;
    private GameParty? _party;
    private Label _title = null!;
    private Label _crafter = null!;
    private Label _forges = null!;
    private PanelContainer _crafting = null!;
    private Label _craftingTitle = null!;
    private Label _craftingDetail = null!;
    private ProgressBar _craftingBar = null!;
    private VBoxContainer _list = null!;
    private Label _empty = null!;

    internal void Bind(GameApplication application, Func<TilePosition, string> locationName)
    {
        _application = application;
        _locationName = locationName;
        _title = GetNode<Label>("%ForgeTitle");
        _crafter = GetNode<Label>("%ForgeCrafter");
        _forges = GetNode<Label>("%ForgeNames");
        _crafting = GetNode<PanelContainer>("%ForgeCrafting");
        _craftingTitle = GetNode<Label>("%ForgeCraftingTitle");
        _craftingDetail = GetNode<Label>("%ForgeCraftingDetail");
        _craftingBar = GetNode<ProgressBar>("%ForgeCraftingBar");
        _list = GetNode<VBoxContainer>("%ForgeList");
        _empty = GetNode<Label>("%ForgeEmpty");
        GetNode<Button>("%ForgeStop").Pressed += StopCrafting;
        GetNode<Button>("%ForgeBack").Pressed += () =>
        {
            Hide();
            Closed?.Invoke();
        };
    }

    internal void Open()
    {
        _party = _application.Parties.Selected;
        BuildRecipes();
        Show();
        Sync();
    }

    internal void Sync()
    {
        if (!Visible || _party is not { } party)
        {
            return;
        }

        _crafter.Text = CrafterText(party);
        SyncCrafting(party);
        foreach (var section in _sections)
        {
            var success = Percent(_application.GetCraftingSuccessChance(party.Id, section.Recipe));
            var loss = Percent(_application.GetCraftingMaterialLossChance(party.Id, section.Recipe));
            var carried = party.Inventory.GetQuantity(section.Recipe.MaterialKey, section.Recipe.Material.Level);
            section.Detail.Text = $"{success}% de sucesso  ·  {loss}% de perder o material  ·  {carried:N0} no inventário";
        }

        foreach (var row in _recipeRows)
        {
            SyncRecipe(party, row);
        }
    }

    private string CrafterText(GameParty party) => party.Leader is { IsAlive: true } crafter
        ? $"Quem fabrica   {crafter.Name}  ·  {HeroStatusLabels.Skill(SkillType.Blacksmithing)} {crafter.Skills[SkillType.Blacksmithing].Points:0.##}"
        : "O grupo precisa de um herói vivo para fabricar.";

    private void SyncCrafting(GameParty party)
    {
        var action = party.ActionQueue.Current;
        var recipe = action?.Request.Recipe;
        _crafting.Visible = recipe is not null;
        if (recipe is null || action is null)
        {
            return;
        }

        var target = action.Request.LimitCount ?? 1;
        var nextAttempt = action.Request.TimeToExecute - action.CurrentTime;
        _craftingTitle.Text = $"Fabricando · {recipe.EquipmentName}";
        _craftingDetail.Text = $"{action.ExecutedCount} de {target} prontos  ·  próxima tentativa em {TrainingLabels.Duration(nextAttempt)}";
        _craftingBar.MaxValue = target;
        _craftingBar.Value = action.ExecutedCount;
    }

    private void SyncRecipe(GameParty party, RecipeRow row)
    {
        var availability = _application.GetCraftingAvailability(party.Id, row.Recipe.EquipmentId);
        var craftable = row.Recipe.CountCraftable(party.Inventory);
        var available = availability == CraftingAvailability.Available;
        row.CraftOne.Disabled = !available;
        row.CraftAll.Disabled = !available || craftable < 2;
        row.CraftOne.Text = availability switch
        {
            CraftingAvailability.NotEnoughMaterial => "Sem material",
            CraftingAvailability.PartyBusy => "Grupo ocupado",
            CraftingAvailability.CrafterAbsent => "Sem herói",
            _ => "Fabricar 1"
        };
        row.CraftAll.Text = craftable > 1 ? $"Fabricar {craftable:N0}" : "Fabricar todos";
    }

    private void BuildRecipes()
    {
        foreach (var child in _list.GetChildren())
        {
            _list.RemoveChild(child);
            child.QueueFree();
        }
        _sections.Clear();
        _recipeRows.Clear();
        if (_party is not { } party)
        {
            return;
        }

        _title.Text = $"Forja · {_locationName(party.Position)}";
        _forges.Text = string.Join(", ", DisplayOrder.ByName(_application.World.GetForges(party.Position), forge => forge.Name).Select(forge => forge.Name));
        var byMaterial = _application.Recipes
            .GroupBy(recipe => (recipe.MaterialKey, recipe.Material.Level))
            .OrderBy(group => group.Key.Level)
            .ThenBy(group => HeroDashboardPresenter.MaterialName(group.First().Material.Name), DisplayOrder.NameComparer);
        foreach (var recipes in byMaterial)
        {
            _list.AddChild(BuildMaterial(recipes.ToArray()));
        }
        _empty.Visible = _sections.Count == 0;
    }

    private PanelContainer BuildMaterial(IReadOnlyList<CraftingRecipe> recipes)
    {
        var material = recipes[0].Material;
        var panel = new PanelContainer();
        var rows = new VBoxContainer();
        rows.AddThemeConstantOverride("separation", 8);
        panel.AddChild(rows);
        rows.AddChild(new Label
        {
            Text = $"{HeroDashboardPresenter.MaterialName(material.Name)}  ·  Nível {material.Level}",
            ThemeTypeVariation = "SectionTitle"
        });
        var detail = new Label { ThemeTypeVariation = "SecondaryLabel" };
        rows.AddChild(detail);
        _sections.Add(new MaterialSection(recipes[0], detail));
        foreach (var recipe in DisplayOrder.ByName(recipes, recipe => recipe.EquipmentName))
        {
            rows.AddChild(BuildRecipe(recipe));
        }
        return panel;
    }

    private PanelContainer BuildRecipe(CraftingRecipe recipe)
    {
        var panel = new PanelContainer { ThemeTypeVariation = "ActivityRow" };
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);
        var labels = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        labels.AddChild(new Label { Text = recipe.EquipmentName });
        var material = HeroDashboardPresenter.MaterialName(recipe.Material.Name).ToLowerInvariant();
        labels.AddChild(new Label
        {
            Text = $"{recipe.MaterialQuantity:N0} de {material} por item  ·  {TrainingLabels.Duration(_application.Config.Crafting.AttemptSeconds)} por tentativa",
            ThemeTypeVariation = "SecondaryLabel"
        });
        var craftOne = CreateButton(() => StartCrafting(recipe, 1));
        var craftAll = CreateButton(() => StartCrafting(recipe, int.MaxValue));
        row.AddChild(labels);
        row.AddChild(craftOne);
        row.AddChild(craftAll);
        panel.AddChild(row);
        _recipeRows.Add(new RecipeRow(recipe, craftOne, craftAll));
        return panel;
    }

    private static Button CreateButton(Action pressed)
    {
        var button = new Button { CustomMinimumSize = new Vector2(140, 36), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        button.Pressed += pressed;
        return button;
    }

    private void StartCrafting(CraftingRecipe recipe, int quantity)
    {
        if (_party is { } party && _application.StartCrafting(party.Id, recipe.EquipmentId, quantity))
        {
            Sync();
        }
    }

    private void StopCrafting()
    {
        if (_party is { } party && party.ActionQueue.CurrentOrNextRequest?.ActionType == PartyActionType.Craft)
        {
            _application.StopActivity(party.Id);
            Sync();
        }
    }

    private static int Percent(float chance) => (int)Math.Round(chance * 100);

    private sealed record MaterialSection(CraftingRecipe Recipe, Label Detail);

    private sealed record RecipeRow(CraftingRecipe Recipe, Button CraftOne, Button CraftAll);
}
