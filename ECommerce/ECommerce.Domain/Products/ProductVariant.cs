namespace ECommerce.Domain.Products;

public class ProductVariant
{
    private ProductVariant() { }

    public Guid Id { get; private set; }

    public Guid ProductId { get; private set; }

    public string Size { get; private set; } = default!;

    public string Color { get; private set; } = default!;

    public int StockQuantity { get; private set; }

    public static ProductVariant Create(
        Guid productId,
        string size,
        string color,
        int stockQuantity,
        Guid? id = null)
    {
        if (productId == Guid.Empty)
        {
            throw new ArgumentException("Product ID is required.", nameof(productId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(size);
        ArgumentException.ThrowIfNullOrWhiteSpace(color);
        size = size.Trim();
        color = color.Trim();

        if (size.Length > 50)
        {
            throw new ArgumentException("Size cannot exceed 50 characters.", nameof(size));
        }

        if (color.Length > 50)
        {
            throw new ArgumentException("Color cannot exceed 50 characters.", nameof(color));
        }

        ArgumentOutOfRangeException.ThrowIfNegative(stockQuantity);

        return new ProductVariant
        {
            Id = id ?? Guid.NewGuid(),
            ProductId = productId,
            Size = size,
            Color = color,
            StockQuantity = stockQuantity,
        };
    }
}
