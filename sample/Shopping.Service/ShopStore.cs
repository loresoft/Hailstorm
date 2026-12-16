using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;

namespace Shopping.Service;

/// <summary>
/// Keeps the products, carts, and orders in memory. Everything is lost when the service stops.
/// </summary>
/// <remarks>
/// Carts are immutable. A change replaces the whole cart, and is tried again when another request replaced it first.
/// </remarks>
public class ShopStore
{
    private readonly ConcurrentDictionary<Guid, Cart> _carts = [];
    private readonly ConcurrentDictionary<Guid, Order> _orders = [];

    public IReadOnlyList<Product> Products { get; } =
    [
        new(1, "Umbrella", "Outdoor", 24.95m),
        new(2, "Rain Jacket", "Clothing", 89.00m),
        new(3, "Rubber Boots", "Clothing", 45.50m),
        new(4, "Weather Station", "Electronics", 129.99m),
        new(5, "Lightning Detector", "Electronics", 64.25m),
        new(6, "Waterproof Notebook", "Outdoor", 12.75m),
        new(7, "Storm Lantern", "Outdoor", 34.00m),
        new(8, "Wool Socks", "Clothing", 9.99m),
    ];

    public Product? FindProduct(int id) => Products.FirstOrDefault(product => product.Id == id);

    public Cart CreateCart()
    {
        var cart = new Cart(Guid.NewGuid(), []);
        _carts[cart.Id] = cart;

        return cart;
    }

    public Cart? FindCart(Guid id) => _carts.GetValueOrDefault(id);

    public bool DeleteCart(Guid id) => _carts.TryRemove(id, out _);

    /// <summary>
    /// Replaces the items of a cart.
    /// </summary>
    /// <param name="id">The cart to change.</param>
    /// <param name="update">Returns the new items. It can be called more than once.</param>
    /// <returns>The changed cart, or <see langword="null"/> when it does not exist.</returns>
    public Cart? UpdateCart(Guid id, Func<ImmutableList<CartItem>, ImmutableList<CartItem>> update)
    {
        while (_carts.TryGetValue(id, out var cart))
        {
            var updated = cart with { Items = update(cart.Items) };

            if (_carts.TryUpdate(id, updated, cart))
                return updated;
        }

        return null;
    }

    /// <summary>
    /// Replaces a cart with an order, unless the cart was changed or removed after it was read.
    /// </summary>
    public bool TryCheckout(Cart cart, [NotNullWhen(true)] out Order? order)
    {
        order = null;

        if (!_carts.TryRemove(KeyValuePair.Create(cart.Id, cart)))
            return false;

        order = new Order(Guid.NewGuid(), DateTimeOffset.UtcNow, cart.Items, cart.Total);
        _orders[order.Id] = order;

        return true;
    }

    public Order? FindOrder(Guid id) => _orders.GetValueOrDefault(id);
}
