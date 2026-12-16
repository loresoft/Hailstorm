using Hailstorm;

namespace Shopping.Performance.Steps;

public class CreateCartStep(ShopClient client) : ISequenceStep<CartState>
{
    public async Task ExecuteAsync(ScenarioContext<CartState> context)
    {
        var cart = await client.CreateCartAsync(context.CancellationToken);

        context.State.CartId = cart.Id;
        context.State.Verify(cart.Items, cart.Total);
    }
}
