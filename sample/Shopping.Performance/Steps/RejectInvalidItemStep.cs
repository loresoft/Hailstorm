using System.Net;

using Hailstorm;

namespace Shopping.Performance.Steps;

public class RejectInvalidItemStep(ShopClient client) : ISequenceStep<CartState>
{
    public async Task ExecuteAsync(ScenarioContext<CartState> context)
    {
        var cartId = context.State.CartId;
        var productId = context.State.Products[0].Id;

        await ShopClient.ExpectErrorAsync(
            HttpStatusCode.BadRequest,
            client.AddItemAsync(cartId, productId, quantity: 0, context.CancellationToken));

        await ShopClient.ExpectErrorAsync(
            HttpStatusCode.NotFound,
            client.AddItemAsync(cartId, productId: -1, quantity: 1, context.CancellationToken));
    }
}
