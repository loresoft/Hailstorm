using Hailstorm;

namespace Shopping.Performance.Steps;

/// <summary>
/// Adds random products. The <c>Items</c> parameter is the number of products.
/// </summary>
public class AddItemsStep(ShopClient client) : ISequenceStep<CartState>
{
    // most customers buy one
    private static readonly WeightedChoices<int> Quantities = new()
    {
        { 9, 1 },
        { 1, () => Random.Shared.Next(2, 6) },
    };

    public async Task ExecuteAsync(ScenarioContext<CartState> context)
    {
        var state = context.State;
        var count = context.Parameters.Get("Items", 2);

        foreach (var product in state.Products.Shuffle().Take(count))
        {
            var quantity = Quantities.Next();
            var cart = await client.AddItemAsync(state.CartId, product.Id, quantity, context.CancellationToken);

            state.Expected[product] = quantity;
            state.Verify(cart.Items, cart.Total);
        }
    }
}
