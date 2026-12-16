using Hailstorm;

namespace Shopping.Performance.Steps;

/// <summary>
/// Ends some iterations before the checkout. The <c>AbandonPercent</c> parameter is the share of customers who leave.
/// </summary>
public class AbandonCartStep : ISequenceStep<CartState>
{
    public Task ExecuteAsync(ScenarioContext<CartState> context)
    {
        if (Random.Shared.Next(100) < context.Parameters.Get("AbandonPercent", 0))
            context.Cancel("The customer left the cart.");

        return Task.CompletedTask;
    }
}
