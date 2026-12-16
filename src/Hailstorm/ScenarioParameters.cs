using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace Hailstorm;

/// <summary>
/// Read-only parameters for a scenario. Names are not case-sensitive, and blank values are treated as not set.
/// </summary>
public sealed class ScenarioParameters : ReadOnlyDictionary<string, string>
{
    /// <summary>
    /// Merges the specified sources; later sources override earlier ones.
    /// </summary>
    /// <param name="sources">The sources to merge. A blank value removes the value of an earlier source.</param>
    public ScenarioParameters(params IEnumerable<IReadOnlyDictionary<string, string?>> sources)
        : base(Merge(sources))
    {
    }

    /// <summary>
    /// Gets a parameter that must be set.
    /// </summary>
    /// <param name="name">The parameter name.</param>
    /// <returns>The parameter value.</returns>
    /// <exception cref="InvalidOperationException">The parameter is not set.</exception>
    public string GetRequired(string name)
    {
        return TryGetValue(name, out var value)
            ? value
            : throw new InvalidOperationException($"Parameter '{name}' is required.");
    }

    /// <summary>
    /// Gets a parameter converted to <typeparamref name="T"/>, or the default value when it is not set.
    /// </summary>
    /// <typeparam name="T">The type to convert to. The value is parsed with the invariant culture.</typeparam>
    /// <param name="name">The parameter name.</param>
    /// <param name="defaultValue">The value to return when the parameter is not set.</param>
    /// <returns>The converted value, or <paramref name="defaultValue"/>.</returns>
    /// <exception cref="InvalidOperationException">The value cannot be converted to <typeparamref name="T"/>.</exception>
    [return: NotNullIfNotNull(nameof(defaultValue))]
    public T? Get<T>(string name, T? defaultValue = default)
        where T : IParsable<T>
    {
        if (!TryGetValue(name, out var value))
            return defaultValue;

        // the value is left out of the message because it can be a secret
        return T.TryParse(value, CultureInfo.InvariantCulture, out var result)
            ? result
            : throw new InvalidOperationException($"Parameter '{name}' is not a valid {typeof(T).Name}.");
    }

    private static Dictionary<string, string> Merge(IEnumerable<IReadOnlyDictionary<string, string?>> sources)
    {
        var merged = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (name, value) in sources.SelectMany(source => source))
        {
            if (string.IsNullOrWhiteSpace(value))
                merged.Remove(name);
            else
                merged[name] = value;
        }

        return merged;
    }
}
