namespace ECommerce.Infrastructure.Persistence;

using ECommerce.Domain.Products;
using Microsoft.EntityFrameworkCore;

public static class CatalogSeeder
{
    private static readonly SampleProduct[] Products =
    [
        new(
            new Guid("64a9c2c9-0dc0-4c17-91d1-f04c671a0001"),
            "Тениски",
            "Памучна тениска",
            "Класическа тениска от мек памук.",
            29.90m,
            ProductAudience.Women,
            "Бял",
            false,
            "/images/products/women-tshirt.jpg"),
        new(
            new Guid("64a9c2c9-0dc0-4c17-91d1-f04c671a0002"),
            "Суичъри",
            "Суичър с качулка",
            "Удобен суичър за всеки ден.",
            59.90m,
            ProductAudience.Men,
            "Черен",
            false,
            "/images/products/men-hoodie.jpg"),
        new(
            new Guid("64a9c2c9-0dc0-4c17-91d1-f04c671a0003"),
            "Панталони",
            "Прав панталон",
            "Панталон с удобна права кройка.",
            69.90m,
            ProductAudience.Men,
            "Син",
            false,
            "/images/products/men-trousers.jpg"),
        new(
            new Guid("64a9c2c9-0dc0-4c17-91d1-f04c671a0004"),
            "Рокли",
            "Елегантна черна рокля",
            "Рокля с изчистена линия.",
            79.90m,
            ProductAudience.Women,
            "Черен",
            false,
            "/images/products/women-dress.jpg"),
        new(
            new Guid("64a9c2c9-0dc0-4c17-91d1-f04c671a0005"),
            "Панталони",
            "Широк дънков панталон",
            "Свободен дънков панталон за всеки ден.",
            64.90m,
            ProductAudience.Women,
            "Син",
            false,
            "/images/products/women-jeans.jpg"),
        new(
            new Guid("64a9c2c9-0dc0-4c17-91d1-f04c671a0006"),
            "Суичъри",
            "Дамски суичър с качулка",
            "Мек суичър в ежедневен стил.",
            54.90m,
            ProductAudience.Women,
            "Сив",
            false,
            "/images/products/women-hoodie.jpg"),
        new(
            new Guid("64a9c2c9-0dc0-4c17-91d1-f04c671a0007"),
            "Якета и палта",
            "Дамско палто",
            "Палто за прохладните дни.",
            119.90m,
            ProductAudience.Women,
            "Бежов",
            false,
            "/images/products/women-coat.jpg"),
        new(
            new Guid("64a9c2c9-0dc0-4c17-91d1-f04c671a0008"),
            "Обувки",
            "Дамски бели кецове",
            "Леки кецове за ежедневието.",
            49.90m,
            ProductAudience.Women,
            "Бял",
            true,
            "/images/products/women-sneakers.jpg"),
        new(
            new Guid("64a9c2c9-0dc0-4c17-91d1-f04c671a0009"),
            "Тениски",
            "Мъжка бяла тениска",
            "Класическа тениска с къс ръкав.",
            29.90m,
            ProductAudience.Men,
            "Бял",
            false,
            "/images/products/men-tshirt.jpg"),
        new(
            new Guid("64a9c2c9-0dc0-4c17-91d1-f04c671a0010"),
            "Обувки",
            "Мъжки черни кецове",
            "Ежедневни кецове в черно.",
            69.90m,
            ProductAudience.Men,
            "Черен",
            true,
            "/images/products/men-sneakers.jpg"),
    ];

    public static async Task SeedAsync(ApplicationDbContext db, CancellationToken cancellationToken = default)
    {
        var categoryIds = new Dictionary<string, Guid>();

        foreach (var name in Products.Select(x => x.Category).Distinct())
        {
            var category = await db.Categories.SingleOrDefaultAsync(x => x.Name == name, cancellationToken);

            if (category is null)
            {
                category = Category.Create(name);
                db.Categories.Add(category);
            }

            categoryIds[name] = category.Id;
        }

        await db.SaveChangesAsync(cancellationToken);

        foreach (var sample in Products)
        {
            var product = await db.Products.SingleOrDefaultAsync(x => x.Id == sample.Id, cancellationToken);

            if (product is null)
            {
                db.Products.Add(Product.Create(
                    sample.Name,
                    sample.Description,
                    sample.Price,
                    categoryIds[sample.Category],
                    sample.Id,
                    sample.Audience));
            }
            else if (product.Audience is null)
            {
                db.Entry(product).Property(x => x.Audience).CurrentValue = sample.Audience;
            }
        }

        await db.SaveChangesAsync(cancellationToken);

        foreach (var sample in Products)
        {
            var sizes = sample.IsFootwear
                ? sample.Audience == ProductAudience.Women
                    ? new[] { "36", "37", "38", "39", "40" }
                    : new[] { "40", "41", "42", "43", "44" }
                : new[] { "S", "M", "L", "XL" };

            for (var index = 0; index < sizes.Length; index++)
            {
                var size = sizes[index];
                var exists = await db.ProductVariants.AnyAsync(
                    x => x.ProductId == sample.Id && x.Size == size && x.Color == sample.Color,
                    cancellationToken);

                if (!exists)
                {
                    var stock = index == sizes.Length - 1 ? 0 : (index + 1) * 3;
                    db.ProductVariants.Add(ProductVariant.Create(sample.Id, size, sample.Color, stock));
                }
            }

            var image = await db.ProductImages.SingleOrDefaultAsync(
                x => x.ProductId == sample.Id && x.SortOrder == 0,
                cancellationToken);

            if (image is null)
            {
                db.ProductImages.Add(ProductImage.Create(
                    sample.Id,
                    sample.ImagePath,
                    sample.Name,
                    0));
            }
            else if (image.Url == $"https://example.com/catalog/{sample.Id}.jpg")
            {
                db.Entry(image).Property(x => x.Url).CurrentValue = sample.ImagePath;
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private sealed record SampleProduct(
        Guid Id,
        string Category,
        string Name,
        string Description,
        decimal Price,
        ProductAudience Audience,
        string Color,
        bool IsFootwear,
        string ImagePath);
}
