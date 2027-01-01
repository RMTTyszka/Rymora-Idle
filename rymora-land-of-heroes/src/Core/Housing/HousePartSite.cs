using RymoraLandOfHeroes.Core.Party;

namespace RymoraLandOfHeroes.Core.Housing;

/// <summary>
/// One part of a house under construction (Ramiro, 2027-01-01): the progress it has and the materials the player put into the
/// site for it. Materials are used first in, first out, as the progress passes the units they are worth.
/// </summary>
public sealed class HousePartSite
{
    private readonly List<Item> _deposits = [];

    public HousePartSite(HousePart part, int progress = 0, IEnumerable<Item>? deposits = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(progress);
        Part = part;
        Progress = progress;
        _deposits.AddRange(deposits ?? []);
    }

    public HousePart Part { get; }
    public int Progress { get; private set; }

    /// <summary>The stacks waiting in the site, the oldest first.</summary>
    public IReadOnlyList<Item> Deposits => _deposits;

    public int DepositedUnits => _deposits.Sum(item => item.Quantity);

    public bool IsComplete(HousePartRequirement requirement) => Progress >= requirement.Total;

    /// <summary>The most progress the part can reach now: what the units used and the units waiting are worth. A part with no material has no cap.</summary>
    public int Reach(HousePartRequirement requirement) => requirement.Material is null
        ? requirement.Total
        : requirement.ProgressOf(requirement.UnitsUsedAt(Progress) + DepositedUnits);

    /// <summary>Whether a test can add progress: the part is not complete and the materials it has cover more of it.</summary>
    public bool CanAdvance(HousePartRequirement requirement) => !IsComplete(requirement) && Reach(requirement) > Progress;

    /// <summary>How many more units of material the part can take before it has all the units it needs.</summary>
    public int UnitsStillNeeded(HousePartRequirement requirement) =>
        Math.Max(0, requirement.UnitsNeeded - requirement.UnitsUsedAt(Progress) - DepositedUnits);

    /// <summary>How many units of <paramref name="item"/> the part takes now: none when it does not accept it, otherwise up to what it still needs.</summary>
    public int AcceptedUnits(HousePartRequirement requirement, Item item) =>
        requirement.Accepts(item) ? Math.Min(item.Quantity, UnitsStillNeeded(requirement)) : 0;

    /// <summary>Puts units into the site after the ones already there.</summary>
    public void Deposit(Item item)
    {
        if (_deposits.Count > 0 && _deposits[^1] is { } last && last.Key == item.Key && last.Level == item.Level)
        {
            _deposits[^1] = last.WithQuantity(last.Quantity + item.Quantity);
        }
        else
        {
            _deposits.Add(item);
        }
    }

    /// <summary>
    /// Adds the progress a test gave, as far as the part reaches, and uses the units the progress passed, the oldest first.
    /// Returns the progress actually added.
    /// </summary>
    public int Advance(int gained, HousePartRequirement requirement)
    {
        var added = Math.Max(0, Math.Min(gained, Reach(requirement) - Progress));
        var unitsBefore = requirement.UnitsUsedAt(Progress);
        Progress += added;
        Consume(requirement.UnitsUsedAt(Progress) - unitsBefore);
        return added;
    }

    private void Consume(int units)
    {
        while (units > 0 && _deposits.Count > 0)
        {
            var oldest = _deposits[0];
            var used = Math.Min(units, oldest.Quantity);
            units -= used;
            if (used == oldest.Quantity)
            {
                _deposits.RemoveAt(0);
            }
            else
            {
                _deposits[0] = oldest.WithQuantity(oldest.Quantity - used);
            }
        }
    }

    public HousePartStatus StatusOf(HousePartRequirement requirement) =>
        new(requirement, Progress, DepositedUnits, UnitsStillNeeded(requirement), CanAdvance(requirement));
}
