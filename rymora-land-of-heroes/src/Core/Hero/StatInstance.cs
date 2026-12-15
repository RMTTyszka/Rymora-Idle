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

    /// <summary>The base points plus what the stat's bonus source gives right now, such as the attribute points of a race.</summary>
    public float Points => BasePoints + (_bonus?.Invoke() ?? 0);

    public float ValueDivisor { get; }

    public float GetValue() => Points / ValueDivisor;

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
