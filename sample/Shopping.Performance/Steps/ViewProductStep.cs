using Hailstorm;

namespace Shopping.Performance.Steps;

public class ViewProductStep(ShopClient client) : ISequenceStep<CartState>
{
    public async Task ExecuteAsync(ScenarioContext<CartState> context)
    {
        var products = context.State.Products;
        var product = products[Random.Shared.Next(products.Count)];

        var actual = await client.GetProductAsync(product.Id, context.CancellationToken);

        if (actual != product)
            throw new InvalidOperationException("The product is not the same as in the list.");
    }
}
