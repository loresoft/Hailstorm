using System.Net;

using Hailstorm;

namespace Shopping.Performance.Steps;

public class RejectMissingKeyStep(IHttpClientFactory factory) : ISequenceStep<CartState>
{
    public const string ClientName = "Anonymous";

    public Task ExecuteAsync(ScenarioContext<CartState> context)
    {
        var client = new ShopClient(factory.CreateClient(ClientName));

        return ShopClient.ExpectErrorAsync(HttpStatusCode.Unauthorized, client.CreateCartAsync(context.CancellationToken));
    }
}
