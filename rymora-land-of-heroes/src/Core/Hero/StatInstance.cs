namespace RymoraLandOfHeroes.Core.Hero;

public sealed class StatInstance
{
    private Func<float>? _bonus;

    public StatInstance(float points, float valueDivisor)
    {
        if (valueDivisor <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(valueDivisor), "Value divisor must be positive.");
        }

        BasePoints = points;
        ValueDivisor = valueDivisor;
    }

    /// <summary>The points the creature earned or was given: the only part of a stat that is saved.</summary>
    public float BasePoints { get; private set; }

    /// <summary>
    /// The base points plus what the stat's bonus source gives right now, such as the attribute points of a race, never below
    /// <see cref="Minimum"/>.
    /// </summary>
    public float Points => Math.Max(Minimum, BasePoints + (_bonus?.Invoke() ?? 0));

    /// <summary>The points the stat reads as with <paramref name="bonus"/> points on top, such as an effect's, never below <see cref="Minimum"/>.</summary>
    public float PointsWith(float bonus) => Math.Max(Minimum, Points + bonus);

    /// <summary>The fewest points the stat reads as, whatever its base and bonus. None unless set, as for skills.</summary>
    public float Minimum { get; internal set; } = float.NegativeInfinity;

    public float ValueDivisor { get; }

    public float GetValue() => Points / ValueDivisor;

    /// <summary>The value of the stat with <paramref name="bonus"/> points on top, from <see cref="PointsWith"/>.</summary>
    public float ValueWith(float bonus) => PointsWith(bonus) / ValueDivisor;

    public void AddPoints(float amount)
    {
        BasePoints += amount;
    }

    /// <summary>Makes the stat read its bonus from <paramref name="bonus"/> every time, instead of keeping a copy of it.</summary>
    internal void FollowBonus(Func<float> bonus)
    {
        _bonus = bonus;
    }
}
