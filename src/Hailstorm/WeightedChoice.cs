namespace Hailstorm;

/// <summary>
/// One of the choices in <see cref="WeightedChoices{T}"/>.
/// </summary>
/// <typeparam name="T">The type of the chosen value.</typeparam>
/// <param name="Weight">How often it is chosen, relative to the other weights.</param>
/// <param name="Create">Creates the value when it is chosen.</param>
public sealed record WeightedChoice<T>(int Weight, Func<T> Create);
