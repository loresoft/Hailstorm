using System.Collections;

namespace Hailstorm;

/// <summary>
/// A set of values or functions to choose from at random, so that a test can favor common cases and mix in rare ones.
/// </summary>
/// <remarks>
/// <para>
/// A weight is relative to the total: weights of 9 and 1 are chosen 90% and 10% of the time. A choice with a weight of 0 is never chosen.
/// </para>
/// <para>
/// Add all choices first, such as in a static field. After that, concurrent iterations can share the instance.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// private static readonly WeightedChoices&lt;int&gt; Quantities = new()
/// {
///     { 9, 1 },
///     { 1, () => Random.Shared.Next(2, 6) },
/// };
///
/// var quantity = Quantities.Next();
/// </code>
/// </example>
/// <typeparam name="T">The type of the chosen value. Use a task for asynchronous functions.</typeparam>
public sealed class WeightedChoices<T> : IEnumerable<WeightedChoice<T>>
{
    private readonly List<WeightedChoice<T>> _choices = [];

    /// <summary>
    /// Adds a value.
    /// </summary>
    /// <param name="weight">How often to choose the value, relative to the other weights.</param>
    /// <param name="value">The value to return when it is chosen.</param>
    /// <exception cref="ArgumentOutOfRangeException">The weight is negative.</exception>
    public void Add(int weight, T value) => Add(weight, () => value);

    /// <summary>
    /// Adds a function.
    /// </summary>
    /// <param name="weight">How often to choose the function, relative to the other weights.</param>
    /// <param name="create">Creates the value. Called each time it is chosen, and not called otherwise.</param>
    /// <exception cref="ArgumentOutOfRangeException">The weight is negative.</exception>
    public void Add(int weight, Func<T> create)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(weight);
        ArgumentNullException.ThrowIfNull(create);

        WeightedChoice<T> choice = new(weight, create);
        _choices.Add(choice);
    }

    /// <summary>
    /// Chooses at random.
    /// </summary>
    /// <param name="random">
    /// The source of random numbers. The default is <see cref="Random.Shared"/>. Other instances are not safe for concurrent iterations.
    /// </param>
    /// <returns>The chosen value, or the result of the chosen function.</returns>
    /// <exception cref="InvalidOperationException">No choice has a weight greater than 0.</exception>
    public T Next(Random? random = null)
    {
        if (!_choices.Exists(choice => choice.Weight > 0))
            throw new InvalidOperationException("At least one choice must have a weight greater than 0.");

        return (random ?? Random.Shared).NextWeighted(_choices, choice => choice.Weight).Create();
    }

    /// <inheritdoc />
    public IEnumerator<WeightedChoice<T>> GetEnumerator() => _choices.GetEnumerator();

    /// <inheritdoc />
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
