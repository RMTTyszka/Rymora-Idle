using RymoraLandOfHeroes.Core.Hero;

namespace RymoraLandOfHeroes.Core.Tests.CharacterCreation;

public sealed class PointAllocationTests
{
    [Fact]
    public void A_new_allocation_has_spent_nothing_and_is_not_complete()
    {
        var allocation = new PointAllocation<AttributeType>(20, 15);

        Assert.Equal(0, allocation.Spent);
        Assert.Equal(20, allocation.Remaining);
        Assert.False(allocation.IsComplete);
    }

    [Fact]
    public void Adding_a_point_spends_one_from_the_budget()
    {
        var allocation = new PointAllocation<AttributeType>(20, 15);

        Assert.True(allocation.TryAdd(AttributeType.Strength));

        Assert.Equal(1, allocation[AttributeType.Strength]);
        Assert.Equal(19, allocation.Remaining);
    }

    [Fact]
    public void One_stat_takes_at_most_the_cap_in_distributed_points()
    {
        var allocation = new PointAllocation<AttributeType>(20, 15);

        for (var point = 0; point < 15; point++)
        {
            Assert.True(allocation.TryAdd(AttributeType.Strength));
        }

        Assert.False(allocation.CanAdd(AttributeType.Strength));
        Assert.False(allocation.TryAdd(AttributeType.Strength));
        Assert.Equal(15, allocation[AttributeType.Strength]);
        Assert.True(allocation.CanAdd(AttributeType.Agility));
    }

    [Fact]
    public void Points_cannot_exceed_the_budget_and_the_allocation_is_then_complete()
    {
        var allocation = new PointAllocation<AttributeType>(20, 15);
        var stats = Enum.GetValues<AttributeType>();
        var added = 0;
        foreach (var stat in stats)
        {
            while (allocation.TryAdd(stat))
            {
                added++;
            }
        }

        Assert.Equal(20, added);
        Assert.Equal(0, allocation.Remaining);
        Assert.True(allocation.IsComplete);
        Assert.False(allocation.CanAdd(stats[^1]));
    }

    [Fact]
    public void Removing_a_point_returns_it_to_the_budget_and_never_goes_below_zero()
    {
        var allocation = new PointAllocation<SkillType>(50, 30);
        allocation.TryAdd(SkillType.Mining);

        Assert.True(allocation.TryRemove(SkillType.Mining));
        Assert.False(allocation.CanRemove(SkillType.Mining));
        Assert.False(allocation.TryRemove(SkillType.Mining));

        Assert.Equal(0, allocation[SkillType.Mining]);
        Assert.Equal(50, allocation.Remaining);
    }

    [Theory]
    [InlineData(0, 5)]
    [InlineData(5, 0)]
    public void A_budget_or_cap_that_is_not_positive_is_rejected(int budget, int cap)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PointAllocation<SkillType>(budget, cap));
    }
}
