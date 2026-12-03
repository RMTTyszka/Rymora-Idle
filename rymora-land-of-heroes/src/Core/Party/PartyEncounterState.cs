namespace RymoraLandOfHeroes.Core.Party;

public sealed class PartyEncounterState
{
    public float TravelSecondsSinceReset { get; private set; }
    public float GatheringSecondsSinceReset { get; private set; }

    public void AddTravelTime(float deltaTime)
    {
        if (!float.IsFinite(deltaTime) || deltaTime < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(deltaTime), "Travel time must be finite and non-negative.");
        }

        TravelSecondsSinceReset += deltaTime;
    }

    public void Reset()
    {
        TravelSecondsSinceReset = 0;
        GatheringSecondsSinceReset = 0;
    }

    public void AddGatheringTime(float deltaTime)
    {
        if (!float.IsFinite(deltaTime) || deltaTime < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(deltaTime), "Gathering time must be finite and non-negative.");
        }

        GatheringSecondsSinceReset += deltaTime;
    }

    public void Restore(float travelSecondsSinceReset, float gatheringSecondsSinceReset = 0)
    {
        if (!float.IsFinite(travelSecondsSinceReset) || travelSecondsSinceReset < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(travelSecondsSinceReset), "Encounter travel time must be finite and non-negative.");
        }

        if (!float.IsFinite(gatheringSecondsSinceReset) || gatheringSecondsSinceReset < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(gatheringSecondsSinceReset), "Encounter gathering time must be finite and non-negative.");
        }

        TravelSecondsSinceReset = travelSecondsSinceReset;
        GatheringSecondsSinceReset = gatheringSecondsSinceReset;
    }
}
