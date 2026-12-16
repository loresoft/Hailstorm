using Hailstorm;

namespace Shopping.Performance.Steps;

/// <summary>
/// Removes one product. The cart needs another one to be able to check out.
/// </summary>
public class RemoveItemStep(ShopClient client) : ISequenceStep<CartState>
{
    public async Task ExecuteAsync(ScenarioContext<CartState> context)
    {
        var state = context.State;

        if (state.Expected.Count < 2)
            throw new InvalidOperationException("The Items parameter must be 2 or more.");

        var product = state.Expected.Keys.Last();

        var cart = await client.RemoveItemAsync(state.CartId, product.Id, context.CancellationToken);

        state.Expected.Remove(product);
        state.Verify(cart.Items, cart.Total);
    }
}
