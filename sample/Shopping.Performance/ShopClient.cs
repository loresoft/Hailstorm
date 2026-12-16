using System.Net;

namespace Shopping.Performance;

// the models are not shared with the service, so that the test finds a change that breaks clients

public record Product(int Id, string Name, decimal Price);

public record CartItem(int ProductId, int Quantity);

public record Cart(Guid Id, IReadOnlyList<CartItem> Items, decimal Total);

public record Order(Guid Id, IReadOnlyList<CartItem> Items, decimal Total);

/// <summary>
/// Calls the shopping cart service. A response that is not successful throws an <see cref="HttpRequestException"/>.
/// </summary>
public class ShopClient(HttpClient client)
{
    public Task<IReadOnlyList<Product>> GetProductsAsync(CancellationToken cancellationToken)
        => SendAsync<IReadOnlyList<Product>>(HttpMethod.Get, "products", null, cancellationToken);

    public Task<Product> GetProductAsync(int id, CancellationToken cancellationToken)
        => SendAsync<Product>(HttpMethod.Get, $"products/{id}", null, cancellationToken);

    public Task<Cart> CreateCartAsync(CancellationToken cancellationToken)
        => SendAsync<Cart>(HttpMethod.Post, "carts", null, cancellationToken);

    public Task<Cart> GetCartAsync(Guid id, CancellationToken cancellationToken)
        => SendAsync<Cart>(HttpMethod.Get, $"carts/{id}", null, cancellationToken);

    public Task<Cart> AddItemAsync(Guid id, int productId, int quantity, CancellationToken cancellationToken)
        => SendAsync<Cart>(HttpMethod.Post, $"carts/{id}/items", new { productId, quantity }, cancellationToken);

    public Task<Cart> UpdateItemAsync(Guid id, int productId, int quantity, CancellationToken cancellationToken)
        => SendAsync<Cart>(HttpMethod.Put, $"carts/{id}/items/{productId}", new { quantity }, cancellationToken);

    public Task<Cart> RemoveItemAsync(Guid id, int productId, CancellationToken cancellationToken)
        => SendAsync<Cart>(HttpMethod.Delete, $"carts/{id}/items/{productId}", null, cancellationToken);

    public Task<Order> CheckoutAsync(Guid id, CancellationToken cancellationToken)
        => SendAsync<Order>(HttpMethod.Post, $"carts/{id}/checkout", null, cancellationToken);

    public Task<Order> GetOrderAsync(Guid id, CancellationToken cancellationToken)
        => SendAsync<Order>(HttpMethod.Get, $"orders/{id}", null, cancellationToken);

    /// <summary>
    /// Passes when the request fails with the expected status code.
    /// </summary>
    public static async Task ExpectErrorAsync(HttpStatusCode expected, Task request)
    {
        try
        {
            await request;
        }
        catch (HttpRequestException ex) when (ex.StatusCode == expected)
        {
            return;
        }

        throw new InvalidOperationException($"The request succeeded, but should fail with {(int)expected} ({expected}).");
    }

    private async Task<T> SendAsync<T>(HttpMethod method, string path, object? body, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, path);

        if (body is not null)
            request.Content = JsonContent.Create(body);

        using var response = await client.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<T>(cancellationToken)
            ?? throw new InvalidOperationException("The response is empty.");
    }
}
