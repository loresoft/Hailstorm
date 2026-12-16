namespace Hailstorm;

/// <summary>
/// One step in the sequence of a scenario. Register it as a keyed service with the same key as the scenario.
/// </summary>
/// <typeparam name="TState">The type of the state shared by the steps of an iteration.</typeparam>
public interface ISequenceStep<TState>
    where TState : class
{
    /// <summary>
    /// The name of the step in configuration and reports. The default is the type name without the <c>Step</c> suffix.
    /// </summary>
    string Name
    {
        get
        {
            const string suffix = "Step";

            var name = GetType().Name;

            return name.Length > suffix.Length && name.EndsWith(suffix, StringComparison.Ordinal)
                ? name[..^suffix.Length]
                : name;
        }
    }

    /// <summary>
    /// The position of the step in the sequence, lowest first. The default is 0, and steps with the same order run in registration order.
    /// </summary>
    /// <remarks>
    /// Not used when <see cref="ScenarioOptions.Sequence"/> is set.
    /// </remarks>
    int Order => 0;

    /// <summary>
    /// Executes the step. Throw an exception to fail the iteration, or call <see cref="ScenarioContext{TState}.Cancel"/> to end it early without failing.
    /// </summary>
    /// <param name="context">The state, parameters, and services of the iteration.</param>
    /// <returns>A task that completes when the step is done.</returns>
    Task ExecuteAsync(ScenarioContext<TState> context);
}
