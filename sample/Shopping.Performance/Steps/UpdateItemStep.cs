using Hailstorm;

namespace Shopping.Performance.Steps;

public class UpdateItemStep(ShopClient client) : ISequenceStep<CartState>
{
    public async Task ExecuteAsync(ScenarioContext<CartState> context)
    {
        var state = context.State;
        var (product, quantity) = state.Expected.First();

        var cart = await client.UpdateItemAsync(state.CartId, product.Id, quantity + 1, context.CancellationToken);

        state.Expected[product] = quantity + 1;
        state.Verify(cart.Items, cart.Total);
    }
}
