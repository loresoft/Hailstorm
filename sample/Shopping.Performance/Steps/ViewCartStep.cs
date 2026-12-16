using Hailstorm;

namespace Shopping.Performance.Steps;

public class ViewCartStep(ShopClient client) : ISequenceStep<CartState>
{
    public async Task ExecuteAsync(ScenarioContext<CartState> context)
    {
        var cart = await client.GetCartAsync(context.State.CartId, context.CancellationToken);

        context.State.Verify(cart.Items, cart.Total);
    }
}
