using System.Net;

using Hailstorm;

namespace Shopping.Performance.Steps;

/// <summary>
/// Checks that the order is saved, and that the cart cannot be ordered twice.
/// </summary>
public class ConfirmOrderStep(ShopClient client) : ISequenceStep<CartState>
{
    public async Task ExecuteAsync(ScenarioContext<CartState> context)
    {
        var state = context.State;

        var order = await client.GetOrderAsync(state.OrderId, context.CancellationToken);
        state.Verify(order.Items, order.Total);

        await ShopClient.ExpectErrorAsync(HttpStatusCode.NotFound, client.CheckoutAsync(state.CartId, context.CancellationToken));
    }
}
