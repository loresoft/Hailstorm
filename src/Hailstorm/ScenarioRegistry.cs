using Microsoft.Extensions.DependencyInjection;

namespace Hailstorm;

/// <summary>
/// The names of the registered scenarios, which are the string service keys of the <see cref="IScenario"/> services.
/// </summary>
/// <param name="services">The services that contain the registered scenarios.</param>
public sealed class ScenarioRegistry(IServiceCollection services)
{
    /// <summary>
    /// The scenario names in registration order.
    /// </summary>
    public IReadOnlyList<string> Names { get; } =
    [
        .. services
            .Where(service => service.IsKeyedService && service.ServiceType == typeof(IScenario))
            .Select(service => service.ServiceKey)
            .OfType<string>()
            .Distinct()
    ];

    /// <summary>
    /// Finds the registered names that match the specified names; all names when none are specified.
    /// </summary>
    /// <param name="names">The names to find. They are not case-sensitive.</param>
    /// <returns>The names as they are registered, without duplicates.</returns>
    /// <exception cref="InvalidOperationException">No scenarios are registered, or a specified name is not registered.</exception>
    public IReadOnlyList<string> Find(IReadOnlyCollection<string>? names = null)
    {
        if (Names.Count == 0)
            throw new InvalidOperationException($"No scenarios are registered. Register {nameof(IScenario)} as a keyed service.");

        if (names is null || names.Count == 0)
            return Names;

        return
        [
            .. names
                .Select(name => Names.FirstOrDefault(registered => string.Equals(registered, name, StringComparison.OrdinalIgnoreCase))
                    ?? throw new InvalidOperationException($"Scenario '{name}' is not registered. Available scenarios: {string.Join(", ", Names)}"))
                .Distinct()
        ];
    }
}
