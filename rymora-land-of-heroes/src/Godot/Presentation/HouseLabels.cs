using System;
using RymoraLandOfHeroes.Core.Content;
using RymoraLandOfHeroes.Core.Crafting;
using RymoraLandOfHeroes.Core.Housing;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

/// <summary>How the player reads the parts and types of a house.</summary>
internal static class HouseLabels
{
    /// <summary>A part is named by the skill that builds it.</summary>
    public static string Part(HousePart part) => HeroStatusLabels.Skill(part.Skill());

    public static string Material(MaterialKind kind) => kind switch
    {
        MaterialKind.Plank => "Planks",
        MaterialKind.Ingot => "Ingots",
        MaterialKind.Herb => "Herbs",
        _ => EnumLabels.Words(kind)
    };

    /// <summary>What a part asks for: the material and its lowest level, or tests only.</summary>
    public static string Requirement(HousePartRequirement requirement) => requirement.Material is { } kind
        ? $"{Material(kind)} of level {requirement.MinimumLevel} or more"
        : "Tests only";

    public static string Workshop(Workshop workshop) => workshop.ToString();

    /// <summary>What a workstation is for, read from the skill it tests.</summary>
    public static string WorkshopUse(Workshop workshop) => $"Crafts with {HeroStatusLabels.Skill(workshop.Skill())}, as at a place";

    public static string Weight(float weight) => $"{weight:N0}";

    /// <summary>How long a seed still takes to ripen, in the largest unit that fits.</summary>
    public static string Ripening(float seconds) => seconds >= 3600 ? $"{seconds / 3600:0.#} h"
        : seconds >= 60 ? $"{Math.Ceiling(seconds / 60):0} min"
        : $"{Math.Ceiling(seconds):0} s";

    /// <summary>The limits of a type, one short line each, for the cards that offer it.</summary>
    public static string[] Details(HouseType type) =>
    [
        $"Storage {Weight(type.StorageWeight)}",
        $"Keeps {type.KeptAnimals} animals and mounts",
        $"{type.Workstations} workstations",
        $"{type.FurnitureSlots} pieces of furniture",
        type.AllowsPlants ? $"Garden with {type.GardenPlots} plots" : "No garden",
        type.RaisesAnimals ? "Raises animals" : "Does not raise animals"
    ];
}
