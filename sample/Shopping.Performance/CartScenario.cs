using Hailstorm;

namespace Shopping.Performance;

/// <summary>
/// Runs the steps registered with the name of the scenario. The acceptance and performance tests differ in their steps and settings only.
/// </summary>
public class CartScenario : Scenario<CartState>;
