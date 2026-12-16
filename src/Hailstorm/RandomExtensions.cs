namespace Hailstorm;

/// <summary>
/// Weighted random choices, so that a test can favor common cases and mix in rare ones.
/// </summary>
/// <remarks>
/// A weight is relative to the total: weights of 9 and 1 are chosen 90% and 10% of the time. An item with a weight of 0 is never chosen.
/// Use <see cref="Random.Shared"/> in scenarios and steps, because other instances are not safe for concurrent iterations.
/// </remarks>
public static class RandomExtensions
{
    /// <summary>
    /// Gets a random item from a list.
    /// </summary>
    /// <typeparam name="T">The type of the items.</typeparam>
    /// <param name="random">The source of random numbers.</param>
    /// <param name="items">The items to choose from.</param>
    /// <param name="weight">Gets the weight of an item.</param>
    /// <returns>The chosen item.</returns>
    /// <exception cref="ArgumentException">A weight is negative, or no item has a weight greater than 0.</exception>
    public static T NextWeighted<T>(this Random random, IReadOnlyList<T> items, Func<T, int> weight)
    {
        ArgumentNullException.ThrowIfNull(random);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(weight);

        var weights = new int[items.Count];
        var total = 0L;

        for (var i = 0; i < weights.Length; i++)
        {
            weights[i] = weight(items[i]);

            if (weights[i] < 0)
                throw new ArgumentException("A weight must not be negative.", nameof(weight));

            total += weights[i];
        }

        if (total == 0)
            throw new ArgumentException("At least one item must have a weight greater than 0.", nameof(items));

        // the value is below the total, so it runs out before the items do
        var value = random.NextInt64(total);
        var index = 0;

        while (value >= weights[index])
            value -= weights[index++];

        return items[index];
    }
}
