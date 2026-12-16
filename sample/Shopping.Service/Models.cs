using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;

namespace Shopping.Service;

public record Product(int Id, string Name, string Category, decimal Price);

public record CartItem(int ProductId, string Name, decimal Price, int Quantity)
{
    public decimal Total => Price * Quantity;
}

public record Cart(Guid Id, ImmutableList<CartItem> Items)
{
    public decimal Total => Items.Sum(item => item.Total);
}

public record Order(Guid Id, DateTimeOffset Created, ImmutableList<CartItem> Items, decimal Total);

public record AddItemRequest(int ProductId, [Range(1, 100)] int Quantity);

public record UpdateItemRequest([Range(1, 100)] int Quantity);
