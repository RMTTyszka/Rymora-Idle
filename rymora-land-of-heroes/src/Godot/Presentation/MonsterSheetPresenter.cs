using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using RymoraLandOfHeroes.Core.Combat;
using RymoraLandOfHeroes.Core.Discovery;
using RymoraLandOfHeroes.Core.Hero;
using RymoraLandOfHeroes.Core.World;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

/// <summary>Shows what the player knows about one monster. A part the bestiary progress has not reached says when it will be revealed.</summary>
public partial class MonsterSheetPresenter : PanelContainer
{
    private static readonly Color WeaknessColor = new(0.90f, 0.35f, 0.30f);
    private static readonly Color ResistanceColor = new(0.35f, 0.80f, 0.40f);

    internal event Action? Closed;

    private const int PortraitSize = 96;

    private readonly MonsterPortrait _portrait = new(PortraitSize);
    private Label _title = null!;
    private Label _study = null!;
    private ProgressBar _bar = null!;
    private VBoxContainer _sections = null!;

    internal void Bind()
    {
        var header = GetNode<HBoxContainer>("%MonsterSheetTitle/..");
        header.AddChild(_portrait);
        header.MoveChild(_portrait, 0);
        _title = GetNode<Label>("%MonsterSheetTitle");
        _study = GetNode<Label>("%MonsterSheetStudy");
        _bar = GetNode<ProgressBar>("%MonsterSheetBar");
        _sections = GetNode<VBoxContainer>("%MonsterSheetSections");
        GetNode<Button>("%MonsterSheetBack").Pressed += () =>
        {
            Hide();
            Closed?.Invoke();
        };
    }

    /// <summary>Opens the sheet; the portrait shows <paramref name="sprite"/> and stays hidden when the monster has none.</summary>
    internal void Open(MonsterSheet sheet, SpriteDefinition? sprite)
    {
        _portrait.Display(sprite);
        _portrait.Visible = _portrait.HasImage;
        Show();
        Display(sheet);
    }

    internal void Display(MonsterSheet sheet)
    {
        _title.Text = sheet.Name;
        DisplayStudy(sheet);
        foreach (var child in _sections.GetChildren())
        {
            _sections.RemoveChild(child);
            child.QueueFree();
        }

        var amount = sheet.IsKind ? (Func<float, string>)Bonus : Number;
        AddSection(sheet.IsKind ? "Attribute bonuses" : "Attributes", sheet.Attributes, points => Facts(
            points.OrderBy(entry => entry.Key).Select(entry => (HeroStatusLabels.Attribute(entry.Key), amount(entry.Value))), "None"));
        AddSection(sheet.IsKind ? "Skill bonuses" : "Skills", sheet.Skills, points => Facts(
            points.Select(entry => (HeroStatusLabels.Skill(entry.Key), amount(entry.Value))).OrderBy(fact => fact.Item1), "None"));
        AddSection("Weaknesses and resistances", sheet.Weaknesses, DescribeReactions);
        AddSection("Details", sheet.Details, DescribeDetails);
    }

    private void DisplayStudy(MonsterSheet sheet)
    {
        if (sheet.NextThreshold is { } next)
        {
            _study.Text = $"Studied {sheet.Progress} · next discovery at {next}";
            _bar.MaxValue = next;
            _bar.Value = Math.Min(sheet.Progress, next);
        }
        else
        {
            _study.Text = $"Fully studied · {sheet.Progress}";
            _bar.MaxValue = 1;
            _bar.Value = 1;
        }
    }

    private void AddSection<T>(string title, SheetPart<T> part, Func<T, Control> describe) where T : class
    {
        var rows = new VBoxContainer();
        rows.AddThemeConstantOverride("separation", 8);
        rows.AddChild(new Label { Text = title, ThemeTypeVariation = "SectionTitle" });
        rows.AddChild(part.Value is { } value
            ? describe(value)
            : new Label { Text = $"Unknown · revealed at {part.Threshold} studied", ThemeTypeVariation = "SecondaryLabel" });
        var panel = new PanelContainer { ThemeTypeVariation = "ActivityRow" };
        panel.AddChild(rows);
        _sections.AddChild(panel);
    }

    private static Control DescribeReactions(IReadOnlyList<DamageReaction> reactions)
    {
        var rows = new VBoxContainer();
        if (reactions.Count == 0)
        {
            rows.AddChild(new Label { Text = "None known", ThemeTypeVariation = "SecondaryLabel" });
            return rows;
        }

        foreach (var reaction in reactions)
        {
            var (text, tone) = DamageReactionLabels.Describe(reaction);
            var label = new Label { Text = text };
            if (tone != DamageReactionTone.Neutral)
            {
                label.AddThemeColorOverride("font_color", tone == DamageReactionTone.Weakness ? WeaknessColor : ResistanceColor);
            }

            rows.AddChild(label);
        }

        return rows;
    }

    private static Control DescribeDetails(MonsterDetails details)
    {
        var rows = new VBoxContainer();
        rows.AddThemeConstantOverride("separation", 8);
        if (details.Instance is { } instance)
        {
            rows.AddChild(Facts([("Life", Number(instance.MaxLife)), ("Spirit points", instance.MaxSpiritPoints.ToString())]));
            AddList(rows, "Equipment", instance.Equipment);
        }

        AddList(rows, "Powers", details.Powers);
        AddList(rows, "Innate effects", details.InnateEffects);
        AddList(rows, "Innate bonuses", details.PropertyBonuses.OrderBy(entry => entry.Key)
            .Select(entry => $"{HeroStatusLabels.Property(entry.Key)} {entry.Value:+0.##;-0.##}").ToArray());
        AddList(rows, "Drops", details.Drops.Select(drop => $"{drop.Item.Name} · {drop.ChancePercent:0.##}%").ToArray());
        return rows;
    }

    private static void AddList(VBoxContainer rows, string title, IReadOnlyList<string> entries)
    {
        rows.AddChild(new Label { Text = title, ThemeTypeVariation = "StatusLabel" });
        rows.AddChild(new Label
        {
            Text = entries.Count == 0 ? "None" : string.Join(", ", entries),
            ThemeTypeVariation = "SecondaryLabel",
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        });
    }

    private static Control Facts(IEnumerable<(string Name, string Value)> facts, string whenEmpty)
    {
        var entries = facts.ToArray();
        return entries.Length == 0 ? new Label { Text = whenEmpty, ThemeTypeVariation = "SecondaryLabel" } : Facts(entries);
    }

    private static GridContainer Facts(IEnumerable<(string Name, string Value)> facts)
    {
        var grid = new GridContainer { Columns = 4 };
        grid.AddThemeConstantOverride("h_separation", 18);
        grid.AddThemeConstantOverride("v_separation", 4);
        foreach (var (name, value) in facts)
        {
            grid.AddChild(new Label { Text = name, ThemeTypeVariation = "SecondaryLabel", SizeFlagsHorizontal = SizeFlags.ExpandFill });
            grid.AddChild(new Label { Text = value, HorizontalAlignment = HorizontalAlignment.Right });
        }

        return grid;
    }

    private static string Number(float value) => value.ToString("0.##");

    private static string Bonus(float value) => value.ToString("+0.##;-0.##");
}
