namespace Hailstorm.Tests;

public sealed class ScenarioParametersTests
{
    private readonly ScenarioParameters _sut = new(
        new Dictionary<string, string?> { ["Amount"] = "10.50", ["Blank"] = " ", ["Cleared"] = "value", ["Text"] = "first" },
        new Dictionary<string, string?> { ["text"] = "second", ["Cleared"] = "" });

    [Fact]
    public void Get_LaterSource_OverridesEarlierSource()
    {
        Assert.Equal("second", _sut.Get<string>("TEXT"));
    }

    [Theory]
    [InlineData("Missing")]
    [InlineData("Blank")]
    [InlineData("Cleared")]
    public void Get_NotSet_ReturnsDefault(string name)
    {
        Assert.Equal(5, _sut.Get(name, 5));
    }

    [Fact]
    public void Get_Decimal_UsesInvariantCulture()
    {
        Assert.Equal(10.50m, _sut.Get<decimal>("Amount"));
    }

    [Fact]
    public void Get_InvalidValue_ThrowsWithoutValue()
    {
        var error = Assert.Throws<InvalidOperationException>(() => _sut.Get<int>("Text"));

        Assert.Contains("'Text'", error.Message);
        Assert.DoesNotContain("second", error.Message);
    }

    [Theory]
    [InlineData("Missing")]
    [InlineData("Blank")]
    public void GetRequired_NotSet_Throws(string name)
    {
        Assert.Throws<InvalidOperationException>(() => _sut.GetRequired(name));
    }
}
