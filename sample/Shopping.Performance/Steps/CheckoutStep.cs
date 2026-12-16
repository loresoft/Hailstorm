using Hailstorm;

namespace Shopping.Performance.Steps;

public class CheckoutStep(ShopClient client) : ISequenceStep<CartState>
{
    public async Task ExecuteAsync(ScenarioContext<CartState> context)
    {
        var order = await client.CheckoutAsync(context.State.CartId, context.CancellationToken);

        context.State.OrderId = order.Id;
        context.State.Verify(order.Items, order.Total);
    }
}
