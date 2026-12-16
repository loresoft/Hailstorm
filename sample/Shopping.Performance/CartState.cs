namespace Shopping.Performance;

/// <summary>
/// What one customer knows. Each iteration has its own.
/// </summary>
public class CartState
{
    public IReadOnlyList<Product> Products { get; set; } = [];

    public Guid CartId { get; set; }

    public Guid OrderId { get; set; }

    /// <summary>
    /// The quantity that the cart should have of each product.
    /// </summary>
    public Dictionary<Product, int> Expected { get; } = [];

    /// <summary>
    /// Fails the step when the items or the total are not what they should be.
    /// </summary>
    public void Verify(IReadOnlyList<CartItem> items, decimal total)
    {
        var expectedItems = Expected.Select(item => (item.Key.Id, item.Value)).Order();
        var actualItems = items.Select(item => (item.ProductId, item.Quantity)).Order();

        if (!expectedItems.SequenceEqual(actualItems))
            throw new InvalidOperationException("The items are not the items that were added.");

        var expectedTotal = Expected.Sum(item => item.Key.Price * item.Value);

        if (total != expectedTotal)
            throw new InvalidOperationException("The total does not match the items.");
    }
}
