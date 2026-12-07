using System.Collections.Frozen;

namespace RymoraLandOfHeroes.Core.Content;

/// <summary>Flat points added to a creature's stats when it is instantiated. Negative amounts are allowed.</summary>
internal static class StatBonuses
{
    public static IReadOnlyDictionary<TStat, float> None<TStat>() where TStat : struct, Enum => FrozenDictionary<TStat, float>.Empty;

    public static IReadOnlyDictionary<TStat, float> Capture<TStat>(IReadOnlyDictionary<TStat, float>? bonuses, string argument)
        where TStat : struct, Enum
    {
        if (bonuses is null)
        {
            return None<TStat>();
        }

        if (bonuses.Any(entry => !Enum.IsDefined(entry.Key) || !float.IsFinite(entry.Value)))
        {
            throw new ArgumentException("Stat bonuses must specify a valid stat and a finite amount.", argument);
        }

        return bonuses.ToFrozenDictionary();
    }

    public static IReadOnlyDictionary<TStat, float> Sum<TStat>(params IReadOnlyDictionary<TStat, float>[] sources)
        where TStat : struct, Enum
    {
        var total = new Dictionary<TStat, float>();
        foreach (var (stat, amount) in sources.SelectMany(source => source))
        {
            total[stat] = total.GetValueOrDefault(stat) + amount;
        }

        return total.ToFrozenDictionary();
    }
}
