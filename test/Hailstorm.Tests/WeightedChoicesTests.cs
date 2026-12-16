namespace Hailstorm.Tests;

public sealed class WeightedChoicesTests
{
    [Fact]
    public void Next_ManyCalls_FollowsWeights()
    {
        var created = 0;

        var choices = new WeightedChoices<string>
        {
            { 9, "common" },
            { 1, () => { created++; return "rare"; } },
            { 0, () => throw new InvalidOperationException("Must not be called.") },
        };

        // a fixed seed makes the distribution repeatable
        var random = new Random(42);

        var counts = Enumerable
            .Range(0, 10_000)
            .CountBy(_ => choices.Next(random))
            .ToDictionary();

        Assert.Equal(["common", "rare"], counts.Keys.Order());
        Assert.InRange(counts["common"], 8_800, 9_200);

        // a function is called only when it is chosen
        Assert.Equal(counts["rare"], created);
    }

    [Fact]
    public async Task Next_AsyncFunction_ReturnsItsResult()
    {
        var choices = new WeightedChoices<Task<string>>
        {
            { 1, () => Task.FromResult("called") },
        };

        Assert.Equal("called", await choices.Next());
    }

    [Fact]
    public void Next_NoPositiveWeight_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => new WeightedChoices<int>().Next());
        Assert.Throws<InvalidOperationException>(() => new WeightedChoices<int> { { 0, 1 } }.Next());
    }

    [Fact]
    public void Add_NegativeWeight_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new WeightedChoices<int> { { -1, 1 } });
    }
}
