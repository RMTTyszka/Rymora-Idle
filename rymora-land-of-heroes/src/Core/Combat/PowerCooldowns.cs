namespace RymoraLandOfHeroes.Core.Combat;

/// <summary>
/// How long each power a creature used must still wait before the creature can use it again. The time is play time and runs
/// in and out of combat alike; each creature waits on its own.
/// </summary>
public sealed class PowerCooldowns
{
    private readonly Dictionary<string, float> _remaining = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The powers still waiting, with the seconds each one has left.</summary>
    public IReadOnlyDictionary<string, float> All => _remaining;

    public float RemainingOf(string powerId) => _remaining.GetValueOrDefault(powerId);

    public bool IsReady(string powerId) => RemainingOf(powerId) <= 0;

    /// <summary>The power was just used: it waits its whole cooldown, when it has one.</summary>
    public void Start(PowerDefinition power)
    {
        ArgumentNullException.ThrowIfNull(power);
        if (power.Cooldown > 0)
        {
            _remaining[power.Id] = power.Cooldown;
        }
    }

    public void Advance(float seconds)
    {
        if (seconds <= 0 || _remaining.Count == 0)
        {
            return;
        }

        foreach (var powerId in _remaining.Keys.ToArray())
        {
            var left = _remaining[powerId] - seconds;
            if (left > 0)
            {
                _remaining[powerId] = left;
            }
            else
            {
                _remaining.Remove(powerId);
            }
        }
    }

    /// <summary>Puts back the saved cooldowns. One of a power removed from the catalog just runs out.</summary>
    public void Restore(IReadOnlyDictionary<string, float>? saved)
    {
        _remaining.Clear();
        foreach (var (powerId, seconds) in saved ?? new Dictionary<string, float>())
        {
            if (float.IsFinite(seconds) && seconds > 0)
            {
                _remaining[powerId] = seconds;
            }
        }
    }
}
