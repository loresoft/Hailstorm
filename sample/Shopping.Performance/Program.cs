using Hailstorm;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

using Shopping.Performance.Steps;

namespace Shopping.Performance;

public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        var builder = HailstormHost.CreateBuilder(args);

        var apiKey = builder.Configuration["ApiKey"];

        builder.Services.AddHttpClient<ShopClient>((services, client) =>
        {
            SetAddress(services, client);
            client.DefaultRequestHeaders.Add("X-API-KEY", apiKey);
        });

        // sends no API key, to test that the service requires one
        builder.Services.AddHttpClient(RejectMissingKeyStep.ClientName, SetAddress);

        // checks the cart operations and their errors, once
        const string acceptance = "Acceptance";

        builder.Services
            .AddKeyedTransient<IScenario, CartScenario>(acceptance)
            .AddKeyedTransient<ISequenceStep<CartState>, RejectMissingKeyStep>(acceptance)
            .AddKeyedTransient<ISequenceStep<CartState>, BrowseProductsStep>(acceptance)
            .AddKeyedTransient<ISequenceStep<CartState>, CreateCartStep>(acceptance)
            .AddKeyedTransient<ISequenceStep<CartState>, RejectEmptyCheckoutStep>(acceptance)
            .AddKeyedTransient<ISequenceStep<CartState>, RejectInvalidItemStep>(acceptance)
            .AddKeyedTransient<ISequenceStep<CartState>, AddItemsStep>(acceptance)
            .AddKeyedTransient<ISequenceStep<CartState>, UpdateItemStep>(acceptance)
            .AddKeyedTransient<ISequenceStep<CartState>, RemoveItemStep>(acceptance)
            .AddKeyedTransient<ISequenceStep<CartState>, ViewCartStep>(acceptance)
            .AddKeyedTransient<ISequenceStep<CartState>, CheckoutStep>(acceptance)
            .AddKeyedTransient<ISequenceStep<CartState>, ConfirmOrderStep>(acceptance);

        // does what a typical customer does, for many customers at once
        const string performance = "Performance";

        builder.Services
            .AddKeyedTransient<IScenario, CartScenario>(performance)
            .AddKeyedTransient<ISequenceStep<CartState>, BrowseProductsStep>(performance)
            .AddKeyedTransient<ISequenceStep<CartState>, ViewProductStep>(performance)
            .AddKeyedTransient<ISequenceStep<CartState>, CreateCartStep>(performance)
            .AddKeyedTransient<ISequenceStep<CartState>, AddItemsStep>(performance)
            .AddKeyedTransient<ISequenceStep<CartState>, ViewCartStep>(performance)
            .AddKeyedTransient<ISequenceStep<CartState>, AbandonCartStep>(performance)
            .AddKeyedTransient<ISequenceStep<CartState>, CheckoutStep>(performance);

        using var host = builder.Build();

        return await host.RunScenariosAsync(args);
    }

    private static void SetAddress(IServiceProvider services, HttpClient client)
    {
        // includes --host and --node, because it is called after the command line is parsed
        client.BaseAddress = services.GetRequiredService<IOptions<HailstormOptions>>().Value.GetAddress();
    }
}
