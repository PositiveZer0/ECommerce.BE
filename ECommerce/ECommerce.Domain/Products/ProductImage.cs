namespace ECommerce.Domain.Products;

public class ProductImage
{
    private ProductImage() { }

    public Guid Id { get; private set; }

    public Guid ProductId { get; private set; }

    public string Url { get; private set; } = default!;

    public string AltText { get; private set; } = default!;

    public int SortOrder { get; private set; }

    public static ProductImage Create(
        Guid productId,
        string url,
        string altText,
        int sortOrder,
        Guid? id = null)
    {
        if (productId == Guid.Empty)
        {
            throw new ArgumentException("Product ID is required.", nameof(productId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(url);
        ArgumentException.ThrowIfNullOrWhiteSpace(altText);
        url = url.Trim();
        altText = altText.Trim();

        if (url.Length > 2048)
        {
            throw new ArgumentException("Image URL cannot exceed 2048 characters.", nameof(url));
        }

        if (altText.Length > 250)
        {
            throw new ArgumentException("Image alt text cannot exceed 250 characters.", nameof(altText));
        }

        ArgumentOutOfRangeException.ThrowIfNegative(sortOrder);

        return new ProductImage
        {
            Id = id ?? Guid.NewGuid(),
            ProductId = productId,
            Url = url,
            AltText = altText,
            SortOrder = sortOrder,
        };
    }
}
