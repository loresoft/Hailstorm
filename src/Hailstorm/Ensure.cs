using System.Collections;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Net;
using System.Runtime.CompilerServices;

namespace Hailstorm;

/// <summary>
/// Checks values in a step. A value that is not as expected throws an exception, which fails the step.
/// </summary>
/// <remarks>
/// The expected value comes first. The message names the checked value with its source code, such as <c>order.Total</c>, unless a name is specified.
/// Messages are written to the report and contain the compared values, so check a secret with <see cref="True"/> instead.
/// </remarks>
[StackTraceHidden]
public static class Ensure
{
    /// <summary>
    /// Checks that a condition is true.
    /// </summary>
    /// <param name="condition">The condition to check.</param>
    /// <param name="message">The whole error message. By default, it contains the source code of the condition.</param>
    /// <param name="expression">Set by the compiler.</param>
    /// <exception cref="InvalidOperationException">The condition is false.</exception>
    public static void True(
        [DoesNotReturnIf(false)] bool condition,
        string? message = null,
        [CallerArgumentExpression(nameof(condition))] string? expression = null)
    {
        if (!condition)
            throw new InvalidOperationException(message ?? $"{expression} is false but true was expected.");
    }

    /// <summary>
    /// Checks that a condition is false.
    /// </summary>
    /// <param name="condition">The condition to check.</param>
    /// <param name="message">The whole error message. By default, it contains the source code of the condition.</param>
    /// <param name="expression">Set by the compiler.</param>
    /// <exception cref="InvalidOperationException">The condition is true.</exception>
    public static void False(
        [DoesNotReturnIf(true)] bool condition,
        string? message = null,
        [CallerArgumentExpression(nameof(condition))] string? expression = null)
    {
        if (condition)
            throw new InvalidOperationException(message ?? $"{expression} is true but false was expected.");
    }

    /// <summary>
    /// Checks that a value is equal to the expected value.
    /// </summary>
    /// <remarks>
    /// Uses the default equality of the type, so two lists with the same items are not equal. Use <see cref="SequenceEqual{T}"/> for lists.
    /// </remarks>
    /// <typeparam name="T">The type of the values.</typeparam>
    /// <param name="expected">The expected value.</param>
    /// <param name="actual">The value to check.</param>
    /// <param name="name">The name of the value in the error message.</param>
    /// <exception cref="InvalidOperationException">The values are not equal.</exception>
    public static void Equal<T>(
        T expected,
        T actual,
        [CallerArgumentExpression(nameof(actual))] string? name = null)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new InvalidOperationException($"{name} is {Format(actual)} but {Format(expected)} was expected.");
    }

    /// <summary>
    /// Checks that a value is not equal to another value, such as the value before an update.
    /// </summary>
    /// <typeparam name="T">The type of the values.</typeparam>
    /// <param name="unexpected">The value that is not allowed.</param>
    /// <param name="actual">The value to check.</param>
    /// <param name="name">The name of the value in the error message.</param>
    /// <exception cref="InvalidOperationException">The values are equal.</exception>
    public static void NotEqual<T>(
        T unexpected,
        T actual,
        [CallerArgumentExpression(nameof(actual))] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(unexpected, actual))
            throw new InvalidOperationException($"{name} is {Format(actual)} but another value was expected.");
    }

    /// <summary>
    /// Checks that a value is equal to or greater than a minimum.
    /// </summary>
    /// <typeparam name="T">The type of the values.</typeparam>
    /// <param name="minimum">The lowest allowed value.</param>
    /// <param name="actual">The value to check.</param>
    /// <param name="name">The name of the value in the error message.</param>
    /// <exception cref="InvalidOperationException">The value is less than the minimum.</exception>
    public static void AtLeast<T>(
        T minimum,
        T actual,
        [CallerArgumentExpression(nameof(actual))] string? name = null)
        where T : struct, IComparable<T>
    {
        if (actual.CompareTo(minimum) < 0)
            throw new InvalidOperationException($"{name} is {Format(actual)} but at least {Format(minimum)} was expected.");
    }

    /// <summary>
    /// Checks that a value is equal to or less than a maximum, such as a limit for the time of a request.
    /// </summary>
    /// <typeparam name="T">The type of the values.</typeparam>
    /// <param name="maximum">The highest allowed value.</param>
    /// <param name="actual">The value to check.</param>
    /// <param name="name">The name of the value in the error message.</param>
    /// <exception cref="InvalidOperationException">The value is greater than the maximum.</exception>
    public static void AtMost<T>(
        T maximum,
        T actual,
        [CallerArgumentExpression(nameof(actual))] string? name = null)
        where T : struct, IComparable<T>
    {
        if (actual.CompareTo(maximum) > 0)
            throw new InvalidOperationException($"{name} is {Format(actual)} but at most {Format(maximum)} was expected.");
    }

    /// <summary>
    /// Checks that a value is <see langword="null"/>, such as an error that must not be set.
    /// </summary>
    /// <param name="value">The value to check.</param>
    /// <param name="name">The name of the value in the error message.</param>
    /// <exception cref="InvalidOperationException">The value is not <see langword="null"/>.</exception>
    public static void Null(
        object? value,
        [CallerArgumentExpression(nameof(value))] string? name = null)
    {
        if (value is not null)
            throw new InvalidOperationException($"{name} is {Format(value)} but null was expected.");
    }

    /// <summary>
    /// Checks that a value is not <see langword="null"/>, such as a response body.
    /// </summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="value">The value to check.</param>
    /// <param name="name">The name of the value in the error message.</param>
    /// <returns>The value.</returns>
    /// <exception cref="InvalidOperationException">The value is <see langword="null"/>.</exception>
    public static T NotNull<T>(
        [NotNull] T? value,
        [CallerArgumentExpression(nameof(value))] string? name = null)
        where T : class
    {
        return value ?? throw new InvalidOperationException($"{name} is null.");
    }

    /// <summary>
    /// Checks that a nullable value is set.
    /// </summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="value">The value to check.</param>
    /// <param name="name">The name of the value in the error message.</param>
    /// <returns>The value.</returns>
    /// <exception cref="InvalidOperationException">The value is <see langword="null"/>.</exception>
    public static T NotNull<T>(
        [NotNull] T? value,
        [CallerArgumentExpression(nameof(value))] string? name = null)
        where T : struct
    {
        return value ?? throw new InvalidOperationException($"{name} is null.");
    }

    /// <summary>
    /// Checks that a text is <see langword="null"/>, empty, or only white space.
    /// </summary>
    /// <param name="value">The text to check.</param>
    /// <param name="name">The name of the text in the error message.</param>
    /// <exception cref="InvalidOperationException">The text has other characters than white space.</exception>
    public static void Empty(
        string? value,
        [CallerArgumentExpression(nameof(value))] string? name = null)
    {
        if (!string.IsNullOrWhiteSpace(value))
            throw new InvalidOperationException($"{name} is {Format(value)} but no text was expected.");
    }

    /// <summary>
    /// Checks that a list is <see langword="null"/> or has no items. To fail when the list is <see langword="null"/>, use <see cref="Count{T}"/> with 0.
    /// </summary>
    /// <param name="items">The list to check.</param>
    /// <param name="name">The name of the list in the error message.</param>
    /// <exception cref="InvalidOperationException">The list has items.</exception>
    public static void Empty(
        IEnumerable? items,
        [CallerArgumentExpression(nameof(items))] string? name = null)
    {
        var count = items?.Cast<object?>().Count() ?? 0;

        if (count != 0)
            throw CreateCountException(name, 0, count);
    }

    /// <summary>
    /// Checks that a text is not <see langword="null"/>, empty, or only white space.
    /// </summary>
    /// <param name="value">The text to check.</param>
    /// <param name="name">The name of the text in the error message.</param>
    /// <returns>The text.</returns>
    /// <exception cref="InvalidOperationException">The text is <see langword="null"/>, empty, or only white space.</exception>
    public static string NotEmpty(
        [NotNull] string? value,
        [CallerArgumentExpression(nameof(value))] string? name = null)
    {
        return string.IsNullOrWhiteSpace(value)
            ? throw new InvalidOperationException($"{name} is empty.")
            : value;
    }

    /// <summary>
    /// Checks that a list is not <see langword="null"/> and has items.
    /// </summary>
    /// <typeparam name="TItems">The type of the list.</typeparam>
    /// <param name="items">The list to check.</param>
    /// <param name="name">The name of the list in the error message.</param>
    /// <returns>The list.</returns>
    /// <exception cref="InvalidOperationException">The list is <see langword="null"/> or has no items.</exception>
    public static TItems NotEmpty<TItems>(
        [NotNull] TItems? items,
        [CallerArgumentExpression(nameof(items))] string? name = null)
        where TItems : class, IEnumerable
    {
        return items is null || !items.Cast<object?>().Any()
            ? throw new InvalidOperationException($"{name} is empty.")
            : items;
    }

    /// <summary>
    /// Checks the number of items in a list.
    /// </summary>
    /// <typeparam name="T">The type of the items.</typeparam>
    /// <param name="expected">The expected number of items.</param>
    /// <param name="items">The list to check.</param>
    /// <param name="name">The name of the list in the error message.</param>
    /// <exception cref="InvalidOperationException">The list is <see langword="null"/> or has another number of items.</exception>
    public static void Count<T>(
        int expected,
        [NotNull] IEnumerable<T>? items,
        [CallerArgumentExpression(nameof(items))] string? name = null)
    {
        var count = NotNull(items, name).Count();

        if (count != expected)
            throw CreateCountException(name, expected, count);
    }

    /// <summary>
    /// Checks that a list has exactly one item.
    /// </summary>
    /// <typeparam name="T">The type of the items.</typeparam>
    /// <param name="items">The list to check.</param>
    /// <param name="name">The name of the list in the error message.</param>
    /// <returns>The item.</returns>
    /// <exception cref="InvalidOperationException">The list is <see langword="null"/>, or does not have exactly one item.</exception>
    public static T Single<T>(
        [NotNull] IEnumerable<T>? items,
        [CallerArgumentExpression(nameof(items))] string? name = null)
    {
        T[] values = [.. NotNull(items, name)];

        return values.Length == 1
            ? values[0]
            : throw CreateCountException(name, 1, values.Length);
    }

    /// <summary>
    /// Checks that a list has an item that matches a condition.
    /// </summary>
    /// <typeparam name="T">The type of the items.</typeparam>
    /// <param name="items">The list to check.</param>
    /// <param name="match">Indicates whether an item is the expected one.</param>
    /// <param name="name">The name of the list in the error message.</param>
    /// <param name="expression">Set by the compiler.</param>
    /// <returns>The first item that matches.</returns>
    /// <exception cref="InvalidOperationException">The list is <see langword="null"/>, or no item matches.</exception>
    public static T Contains<T>(
        [NotNull] IEnumerable<T>? items,
        Func<T, bool> match,
        [CallerArgumentExpression(nameof(items))] string? name = null,
        [CallerArgumentExpression(nameof(match))] string? expression = null)
    {
        ArgumentNullException.ThrowIfNull(match);

        foreach (var item in NotNull(items, name))
        {
            if (match(item))
                return item;
        }

        throw new InvalidOperationException($"{name} has no item that matches {expression}.");
    }

    /// <summary>
    /// Checks that a list has the expected items in the same order. Sort both lists when the order does not matter.
    /// </summary>
    /// <typeparam name="T">The type of the items.</typeparam>
    /// <param name="expected">The expected items.</param>
    /// <param name="actual">The list to check.</param>
    /// <param name="name">The name of the list in the error message.</param>
    /// <exception cref="InvalidOperationException">The list is <see langword="null"/>, or an item is different, missing, or not expected.</exception>
    public static void SequenceEqual<T>(
        IEnumerable<T> expected,
        [NotNull] IEnumerable<T>? actual,
        [CallerArgumentExpression(nameof(actual))] string? name = null)
    {
        ArgumentNullException.ThrowIfNull(expected);

        T[] expectedItems = [.. expected];
        T[] actualItems = [.. NotNull(actual, name)];

        if (actualItems.Length != expectedItems.Length)
            throw CreateCountException(name, expectedItems.Length, actualItems.Length);

        for (var i = 0; i < expectedItems.Length; i++)
        {
            if (!EqualityComparer<T>.Default.Equals(expectedItems[i], actualItems[i]))
                throw new InvalidOperationException($"{name} has {Format(actualItems[i])} at index {i} but {Format(expectedItems[i])} was expected.");
        }
    }

    /// <summary>
    /// Checks the status code of a response.
    /// </summary>
    /// <param name="expected">The expected status code.</param>
    /// <param name="response">The response to check.</param>
    /// <param name="name">The name of the response in the error message.</param>
    /// <exception cref="InvalidOperationException">The response is <see langword="null"/> or has another status code.</exception>
    public static void StatusCode(
        HttpStatusCode expected,
        [NotNull] HttpResponseMessage? response,
        [CallerArgumentExpression(nameof(response))] string? name = null)
    {
        var actual = NotNull(response, name).StatusCode;

        if (actual != expected)
            throw new InvalidOperationException($"{name} has status {Format(actual)} but {Format(expected)} was expected.");
    }

    /// <summary>
    /// Checks that a request fails with the expected status code.
    /// </summary>
    /// <remarks>
    /// For a client that throws an <see cref="HttpRequestException"/> when the status code is not successful.
    /// Use <see cref="StatusCode"/> for a client that returns the response, and <see cref="ThrowsAsync{TException}"/> for a client with its own exception type.
    /// An error without a status code, such as a failed connection, is thrown unchanged.
    /// </remarks>
    /// <param name="expected">The expected status code.</param>
    /// <param name="request">The request to wait for.</param>
    /// <param name="name">The name of the request in the error message.</param>
    /// <returns>A task that completes when the request failed as expected.</returns>
    /// <exception cref="InvalidOperationException">The request succeeded, or failed with another status code.</exception>
    public static async Task FailsAsync(
        HttpStatusCode expected,
        Task request,
        [CallerArgumentExpression(nameof(request))] string? name = null)
    {
        ArgumentNullException.ThrowIfNull(request);

        try
        {
            await request;
        }
        catch (HttpRequestException ex) when (ex.StatusCode == expected)
        {
            return;
        }
        catch (HttpRequestException ex) when (ex.StatusCode is not null)
        {
            throw new InvalidOperationException($"{name} failed with {Format(ex.StatusCode.Value)} but {Format(expected)} was expected.", ex);
        }

        throw new InvalidOperationException($"{name} succeeded but {Format(expected)} was expected.");
    }

    /// <summary>
    /// Checks that an operation throws an exception. An exception of another type is thrown unchanged.
    /// </summary>
    /// <typeparam name="TException">The expected type of the exception, or a base type of it.</typeparam>
    /// <param name="operation">The operation to wait for.</param>
    /// <param name="name">The name of the operation in the error message.</param>
    /// <returns>The exception, for more checks.</returns>
    /// <exception cref="InvalidOperationException">The operation succeeded.</exception>
    public static async Task<TException> ThrowsAsync<TException>(
        Task operation,
        [CallerArgumentExpression(nameof(operation))] string? name = null)
        where TException : Exception
    {
        ArgumentNullException.ThrowIfNull(operation);

        try
        {
            await operation;
        }
        catch (TException ex)
        {
            return ex;
        }

        throw new InvalidOperationException($"{name} succeeded but {typeof(TException).Name} was expected.");
    }

    private static InvalidOperationException CreateCountException(string? name, int expected, int actual)
        => new($"The number of items in {name} is {actual} but {expected} was expected.");

    private static string Format<T>(T value)
    {
        return value switch
        {
            null => "null",
            HttpStatusCode status => $"{(int)status} ({status})",
            // the default format leaves out the fractions of a second, so different times can look the same
            DateTime or DateTimeOffset or TimeOnly => $"'{((IFormattable)value).ToString("O", CultureInfo.InvariantCulture)}'",
            IFormattable formattable => $"'{formattable.ToString(null, CultureInfo.InvariantCulture)}'",
            _ => $"'{value}'",
        };
    }
}
