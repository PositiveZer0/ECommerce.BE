namespace ECommerce.Domain.Products;
public class Product
{
    private Product() { }

    public Guid Id { get; init; }

    public string Name { get; init; } = default!;

    public string Description { get; init; } = default!;

    public decimal Price { get; init; }

    public Guid? CategoryId { get; init; }

    public ProductAudience? Audience { get; private set; }

    public static Product Create(
        string name,
        string description,
        decimal price,
        Guid? categoryId = null,
        Guid? id = null,
        ProductAudience? audience = null)
    {
        if (price < 0 || price > 9999999999999999.99m || decimal.Round(price, 2) != price)
        {
            throw new ArgumentOutOfRangeException(nameof(price), "Price must be a non-negative EUR amount with at most two decimal places.");
        }

        if (audience.HasValue && !Enum.IsDefined(audience.Value))
        {
            throw new ArgumentOutOfRangeException(nameof(audience));
        }

        return new Product
        {
            Id = id ?? Guid.NewGuid(),
            Name = name,
            Description = description,
            Price = price,
            CategoryId = categoryId,
            Audience = audience,
        };
    }
}
