using System.Net;

namespace Hailstorm.Tests;

public sealed class EnsureTests
{
    private sealed record Order(string? Id, decimal Total, bool IsPaid, List<string>? Items);

    private readonly Order _order = new("A1", 12.5m, true, ["apple", "pear"]);
    private readonly Order _empty = new(" ", 0, false, null);

    private static void AssertFails(string message, Action check)
        => Assert.Equal(message, Assert.Throws<InvalidOperationException>(check).Message);

    private static async Task AssertFailsAsync(string message, Func<Task> check)
        => Assert.Equal(message, (await Assert.ThrowsAsync<InvalidOperationException>(check)).Message);

    #region Conditions

    [Fact]
    public void True_Condition_FailsWhenFalse()
    {
        Ensure.True(_order.IsPaid);

        AssertFails("_empty.IsPaid is false but true was expected.", () => Ensure.True(_empty.IsPaid));
        AssertFails("The order is not paid.", () => Ensure.True(_empty.IsPaid, "The order is not paid."));
    }

    [Fact]
    public void False_Condition_FailsWhenTrue()
    {
        Ensure.False(_empty.IsPaid);

        AssertFails("_order.IsPaid is true but false was expected.", () => Ensure.False(_order.IsPaid));
        AssertFails("The order is paid.", () => Ensure.False(_order.IsPaid, "The order is paid."));
    }

    #endregion

    #region Values

    [Fact]
    public void Equal_Values_FailsWhenDifferent()
    {
        Ensure.Equal(12.5m, _order.Total);
        Ensure.Equal<string?>(null, null);

        AssertFails("_order.Total is '12.5' but '10' was expected.", () => Ensure.Equal(10, _order.Total));
        AssertFails("The total is '12.5' but '10' was expected.", () => Ensure.Equal(10, _order.Total, "The total"));
        AssertFails("_empty.Items is null but 'A1' was expected.", () => Ensure.Equal<object?>("A1", _empty.Items));
    }

    [Fact]
    public void Equal_TimesInSameSecond_ShowsDifference()
    {
        var expected = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);
        var actual = expected.AddMilliseconds(1);

        AssertFails(
            "actual is '2026-01-02T03:04:05.0010000Z' but '2026-01-02T03:04:05.0000000Z' was expected.",
            () => Ensure.Equal(expected, actual));
    }

    [Fact]
    public void NotEqual_Values_FailsWhenEqual()
    {
        Ensure.NotEqual("B2", _order.Id);

        AssertFails("_order.Id is 'A1' but another value was expected.", () => Ensure.NotEqual("A1", _order.Id));
    }

    [Fact]
    public void AtLeast_Value_IncludesMinimum()
    {
        Ensure.AtLeast(12.5m, _order.Total);

        AssertFails("_order.Total is '12.5' but at least '13' was expected.", () => Ensure.AtLeast(13, _order.Total));
    }

    [Fact]
    public void AtMost_Value_IncludesMaximum()
    {
        Ensure.AtMost(12.5m, _order.Total);

        AssertFails("_order.Total is '12.5' but at most '12' was expected.", () => Ensure.AtMost(12, _order.Total));
    }

    [Fact]
    public void Null_Value_FailsWhenSet()
    {
        int? number = 1;
        int? missing = null;

        Ensure.Null(_empty.Items);
        Ensure.Null(missing);

        AssertFails("_order.Id is 'A1' but null was expected.", () => Ensure.Null(_order.Id));
        AssertFails("number is '1' but null was expected.", () => Ensure.Null(number));
    }

    [Fact]
    public void NotNull_Value_ReturnsValue()
    {
        int? number = 1;
        int? missing = null;

        Assert.Same(_order.Items, Ensure.NotNull(_order.Items));
        Assert.Equal(1, Ensure.NotNull(number));

        AssertFails("_empty.Items is null.", () => Ensure.NotNull(_empty.Items));
        AssertFails("missing is null.", () => Ensure.NotNull(missing));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void Empty_BlankText_Passes(string? text)
    {
        Ensure.Empty(text);
    }

    [Fact]
    public void Empty_Text_Fails()
    {
        AssertFails("_order.Id is 'A1' but no text was expected.", () => Ensure.Empty(_order.Id));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void NotEmpty_BlankText_Fails(string? text)
    {
        AssertFails("text is empty.", () => Ensure.NotEmpty(text));
    }

    [Fact]
    public void NotEmpty_Text_ReturnsText()
    {
        Assert.Equal("A1", Ensure.NotEmpty(_order.Id));
    }

    #endregion

    #region Lists

    [Fact]
    public void Empty_List_FailsWhenItHasItems()
    {
        int[] none = [];
        int[] numbers = [1, 2];

        Ensure.Empty(none);
        Ensure.Empty(_empty.Items);

        AssertFails("The number of items in _order.Items is 2 but 0 was expected.", () => Ensure.Empty(_order.Items));
        AssertFails("The number of items in numbers is 2 but 0 was expected.", () => Ensure.Empty(numbers));
    }

    [Fact]
    public void NotEmpty_List_ReturnsList()
    {
        int[] none = [];

        // keeps the type of the list
        List<string> items = Ensure.NotEmpty(_order.Items);

        Assert.Same(_order.Items, items);

        AssertFails("none is empty.", () => Ensure.NotEmpty(none));
        AssertFails("_empty.Items is empty.", () => Ensure.NotEmpty(_empty.Items));
    }

    [Fact]
    public void Count_List_FailsWhenDifferent()
    {
        Ensure.Count(2, _order.Items);

        AssertFails("The number of items in _order.Items is 2 but 1 was expected.", () => Ensure.Count(1, _order.Items));
        AssertFails("_empty.Items is null.", () => Ensure.Count(0, _empty.Items));
    }

    [Fact]
    public void Single_List_ReturnsItem()
    {
        string[] one = ["apple"];

        Assert.Equal("apple", Ensure.Single(one));

        AssertFails("The number of items in _order.Items is 2 but 1 was expected.", () => Ensure.Single(_order.Items));
        AssertFails("_empty.Items is null.", () => Ensure.Single(_empty.Items));
    }

    [Fact]
    public void Contains_List_ReturnsMatch()
    {
        Assert.Equal("pear", Ensure.Contains(_order.Items, item => item.StartsWith('p')));

        AssertFails(
            "_order.Items has no item that matches item => item == \"plum\".",
            () => Ensure.Contains(_order.Items, item => item == "plum"));
        AssertFails("_empty.Items is null.", () => Ensure.Contains(_empty.Items, item => item == "plum"));
    }

    [Fact]
    public void SequenceEqual_Lists_ReportsFirstDifference()
    {
        Ensure.SequenceEqual(["apple", "pear"], _order.Items);

        AssertFails(
            "_order.Items has 'pear' at index 1 but 'plum' was expected.",
            () => Ensure.SequenceEqual(["apple", "plum"], _order.Items));
        AssertFails(
            "The number of items in _order.Items is 2 but 1 was expected.",
            () => Ensure.SequenceEqual(["apple"], _order.Items));
        AssertFails("_empty.Items is null.", () => Ensure.SequenceEqual(["apple"], _empty.Items));
    }

    #endregion

    #region Requests

    [Fact]
    public void StatusCode_Response_FailsWhenDifferent()
    {
        using var response = new HttpResponseMessage(HttpStatusCode.Conflict);

        Ensure.StatusCode(HttpStatusCode.Conflict, response);

        AssertFails(
            "response has status 409 (Conflict) but 200 (OK) was expected.",
            () => Ensure.StatusCode(HttpStatusCode.OK, response));
    }

    [Fact]
    public async Task FailsAsync_Request_FailsWhenSucceededOrOtherStatus()
    {
        var conflict = Task.FromException(new HttpRequestException("conflict", null, HttpStatusCode.Conflict));
        var success = Task.CompletedTask;

        await Ensure.FailsAsync(HttpStatusCode.Conflict, conflict);

        await AssertFailsAsync(
            "conflict failed with 409 (Conflict) but 404 (NotFound) was expected.",
            () => Ensure.FailsAsync(HttpStatusCode.NotFound, conflict));
        await AssertFailsAsync(
            "success succeeded but 404 (NotFound) was expected.",
            () => Ensure.FailsAsync(HttpStatusCode.NotFound, success));
    }

    [Fact]
    public async Task FailsAsync_ErrorWithoutStatus_IsThrownUnchanged()
    {
        var error = new HttpRequestException("no connection");

        var actual = await Assert.ThrowsAsync<HttpRequestException>(
            () => Ensure.FailsAsync(HttpStatusCode.NotFound, Task.FromException(error)));

        Assert.Same(error, actual);
    }

    [Fact]
    public async Task ThrowsAsync_Operation_ReturnsException()
    {
        var error = new TimeoutException("too slow");
        var failure = Task.FromException(error);
        var success = Task.CompletedTask;

        Assert.Same(error, await Ensure.ThrowsAsync<TimeoutException>(failure));

        await AssertFailsAsync(
            "success succeeded but TimeoutException was expected.",
            () => Ensure.ThrowsAsync<TimeoutException>(success));
        await Assert.ThrowsAsync<TimeoutException>(() => Ensure.ThrowsAsync<FormatException>(failure));
    }

    #endregion
}
