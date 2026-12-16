using Microsoft.AspNetCore.Http.HttpResults;

namespace Shopping.Service;

public static class ShopEndpoints
{
    public static RouteGroupBuilder MapProducts(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/products");

        group.MapGet("/", (ShopStore store, string? category) => store.Products
            .Where(product => category is null || string.Equals(product.Category, category, StringComparison.OrdinalIgnoreCase)));

        group.MapGet("/{id:int}", Results<Ok<Product>, NotFound> (ShopStore store, int id) =>
            store.FindProduct(id) is { } product
                ? TypedResults.Ok(product)
                : TypedResults.NotFound());

        return group;
    }

    public static RouteGroupBuilder MapCarts(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/carts");

        group.MapPost("/", (ShopStore store) =>
        {
            var cart = store.CreateCart();
            return TypedResults.Created($"/carts/{cart.Id}", cart);
        });

        group.MapGet("/{id:guid}", (ShopStore store, Guid id) => CartOrNotFound(store.FindCart(id)));

        group.MapDelete("/{id:guid}", Results<NoContent, NotFound> (ShopStore store, Guid id) =>
            store.DeleteCart(id)
                ? TypedResults.NoContent()
                : TypedResults.NotFound());

        group.MapPost("/{id:guid}/items", AddItem);
        group.MapPut("/{id:guid}/items/{productId:int}", UpdateItem);

        // succeeds when the product is not in the cart, so that a client can repeat the request
        group.MapDelete("/{id:guid}/items/{productId:int}", (ShopStore store, Guid id, int productId) =>
            CartOrNotFound(store.UpdateCart(id, items => items.RemoveAll(item => item.ProductId == productId))));

        group.MapPost("/{id:guid}/checkout", Checkout);

        return group;
    }

    public static RouteGroupBuilder MapOrders(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/orders");

        group.MapGet("/{id:guid}", Results<Ok<Order>, NotFound> (ShopStore store, Guid id) =>
            store.FindOrder(id) is { } order
                ? TypedResults.Ok(order)
                : TypedResults.NotFound());

        return group;
    }

    private static Results<Ok<Cart>, NotFound> AddItem(ShopStore store, Guid id, AddItemRequest request)
    {
        if (store.FindProduct(request.ProductId) is not { } product)
            return TypedResults.NotFound();

        return CartOrNotFound(store.UpdateCart(id, items =>
        {
            // adding a product again increases its quantity
            var index = items.FindIndex(item => item.ProductId == product.Id);

            return index < 0
                ? items.Add(new CartItem(product.Id, product.Name, product.Price, request.Quantity))
                : items.SetItem(index, items[index] with { Quantity = items[index].Quantity + request.Quantity });
        }));
    }

    private static Results<Ok<Cart>, NotFound> UpdateItem(ShopStore store, Guid id, int productId, UpdateItemRequest request)
    {
        var found = false;

        var cart = store.UpdateCart(id, items =>
        {
            var index = items.FindIndex(item => item.ProductId == productId);
            found = index >= 0;

            return found
                ? items.SetItem(index, items[index] with { Quantity = request.Quantity })
                : items;
        });

        return CartOrNotFound(found ? cart : null);
    }

    private static Results<Created<Order>, NotFound, ProblemHttpResult> Checkout(ShopStore store, Guid id)
    {
        while (store.FindCart(id) is { } cart)
        {
            if (cart.Items.IsEmpty)
                return TypedResults.Problem("The cart is empty.", statusCode: StatusCodes.Status409Conflict);

            // read the cart again when another request changed it
            if (store.TryCheckout(cart, out var order))
                return TypedResults.Created($"/orders/{order.Id}", order);
        }

        return TypedResults.NotFound();
    }

    private static Results<Ok<Cart>, NotFound> CartOrNotFound(Cart? cart)
    {
        return cart is not null
            ? TypedResults.Ok(cart)
            : TypedResults.NotFound();
    }
}
