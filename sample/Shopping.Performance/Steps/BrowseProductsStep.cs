using Hailstorm;

namespace Shopping.Performance.Steps;

public class BrowseProductsStep(ShopClient client) : ISequenceStep<CartState>
{
    public async Task ExecuteAsync(ScenarioContext<CartState> context)
    {
        context.State.Products = await client.GetProductsAsync(context.CancellationToken);

        if (context.State.Products.Count == 0)
            throw new InvalidOperationException("The shop has no products.");
    }
}
