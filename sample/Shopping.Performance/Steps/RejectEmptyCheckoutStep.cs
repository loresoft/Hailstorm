using System.Net;

using Hailstorm;

namespace Shopping.Performance.Steps;

public class RejectEmptyCheckoutStep(ShopClient client) : ISequenceStep<CartState>
{
    public Task ExecuteAsync(ScenarioContext<CartState> context)
    {
        return ShopClient.ExpectErrorAsync(HttpStatusCode.Conflict, client.CheckoutAsync(context.State.CartId, context.CancellationToken));
    }
}
