using Hailstorm;

namespace Shopping.Performance.Steps;

public class BrowseProductsStep(ShopClient client) : ISequenceStep<CartState>
{
    public async Task ExecuteAsync(ScenarioContext<CartState> context)
    {
        var products = await client.GetProductsAsync(context.CancellationToken);

        context.State.Products = Ensure.NotEmpty(products);
    }
}
