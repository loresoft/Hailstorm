namespace Hailstorm.Tests;

public sealed class RandomExtensionsTests
{
    // a fixed seed makes the distribution repeatable
    private readonly Random _sut = new(42);

    [Fact]
    public void NextWeighted_ManyCalls_FollowsWeights()
    {
        (string Name, int Weight)[] items = [("rare", 1), ("never", 0), ("common", 9)];

        var counts = Enumerable
            .Range(0, 10_000)
            .CountBy(_ => _sut.NextWeighted(items, item => item.Weight).Name)
            .ToDictionary();

        Assert.Equal(["common", "rare"], counts.Keys.Order());
        Assert.InRange(counts["common"], 8_800, 9_200);
    }

    [Fact]
    public void NextWeighted_LargeWeights_DoesNotOverflow()
    {
        var item = _sut.NextWeighted(["first", "second"], _ => int.MaxValue);

        Assert.Contains(item, new[] { "first", "second" });
    }

    [Theory]
    [InlineData]
    [InlineData(0, 0)]
    [InlineData(2, -1)]
    public void NextWeighted_InvalidWeights_Throws(params int[] weights)
    {
        Assert.Throws<ArgumentException>(() => _sut.NextWeighted(weights, weight => weight));
    }
}
