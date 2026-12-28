namespace ECommerce.Api.Tests;

using ECommerce.Domain.Products;
using ECommerce.Infrastructure;
using ECommerce.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

public class CatalogPersistenceTests
{
    [Theory]
    [InlineData(-1)]
    [InlineData(1.001)]
    public void ProductRejectsInvalidEurPrices(decimal price)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Product.Create("Shirt", "Description", price));
    }

    [Fact]
    public void VariantRejectsInvalidStockAndMissingValues()
    {
        var productId = Guid.NewGuid();
        Assert.Throws<ArgumentOutOfRangeException>(() => ProductVariant.Create(productId, "M", "Black", -1));
        Assert.Throws<ArgumentException>(() => ProductVariant.Create(productId, " ", "Black", 1));
        Assert.Throws<ArgumentException>(() => ProductVariant.Create(Guid.Empty, "M", "Black", 1));
    }

    [Fact]
    public void ProductRejectsUnknownAudience()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Product.Create(
            "Shirt",
            "Description",
            10m,
            audience: (ProductAudience)999));
    }

    [Fact]
    public async Task SeedIsRepeatableAndPreservesExistingData()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(cancellationToken);
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options;
        await using var db = new ApplicationDbContext(options);
        await db.Database.EnsureCreatedAsync(cancellationToken);
        var existing = Product.Create("Existing product", "Kept intact", 12.50m);
        db.Products.Add(existing);
        await db.SaveChangesAsync(cancellationToken);

        await CatalogSeeder.SeedAsync(db, cancellationToken);
        var variant = await db.ProductVariants.FirstAsync(cancellationToken);
        await db.ProductVariants.Where(x => x.Id == variant.Id)
            .ExecuteUpdateAsync(update => update.SetProperty(x => x.StockQuantity, 42), cancellationToken);
        db.ChangeTracker.Clear();

        await CatalogSeeder.SeedAsync(db, cancellationToken);

        Assert.Equal(6, await db.Categories.CountAsync(cancellationToken));
        Assert.Equal(11, await db.Products.CountAsync(cancellationToken));
        Assert.Equal(42, await db.ProductVariants.CountAsync(cancellationToken));
        Assert.Equal(10, await db.ProductImages.CountAsync(cancellationToken));
        Assert.Equal(10, await db.Products.CountAsync(x => x.CategoryId != null, cancellationToken));
        Assert.Equal(6, await db.Products.CountAsync(x => x.Audience == ProductAudience.Women, cancellationToken));
        Assert.Equal(4, await db.Products.CountAsync(x => x.Audience == ProductAudience.Men, cancellationToken));
        Assert.Equal(42, (await db.ProductVariants.SingleAsync(x => x.Id == variant.Id, cancellationToken)).StockQuantity);
        var original = await db.Products.SingleAsync(x => x.Id == existing.Id, cancellationToken);
        Assert.Null(original.CategoryId);
        Assert.Equal(12.50m, original.Price);
    }

    [Fact]
    public async Task SeedReplacesOnlyKnownPlaceholderImagesAndPreservesCustomValues()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(cancellationToken);
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options;
        await using var db = new ApplicationDbContext(options);
        await db.Database.EnsureCreatedAsync(cancellationToken);
        var firstId = new Guid("64a9c2c9-0dc0-4c17-91d1-f04c671a0001");
        var secondId = new Guid("64a9c2c9-0dc0-4c17-91d1-f04c671a0002");
        var first = Product.Create("Custom shirt", "Existing", 11m, id: firstId);
        var second = Product.Create("Custom hoodie", "Existing", 12m, id: secondId, audience: ProductAudience.Women);
        db.Products.AddRange(first, second);
        db.ProductImages.Add(ProductImage.Create(firstId, $"https://example.com/catalog/{firstId}.jpg", "Original alt", 0));
        db.ProductImages.Add(ProductImage.Create(secondId, "https://example.org/custom.jpg", "Custom alt", 0));
        await db.SaveChangesAsync(cancellationToken);

        await CatalogSeeder.SeedAsync(db, cancellationToken);
        db.ChangeTracker.Clear();
        await CatalogSeeder.SeedAsync(db, cancellationToken);

        var firstImage = await db.ProductImages.SingleAsync(x => x.ProductId == firstId && x.SortOrder == 0, cancellationToken);
        var secondImage = await db.ProductImages.SingleAsync(x => x.ProductId == secondId && x.SortOrder == 0, cancellationToken);
        Assert.Equal("/images/products/women-tshirt.jpg", firstImage.Url);
        Assert.Equal("Original alt", firstImage.AltText);
        Assert.Equal("https://example.org/custom.jpg", secondImage.Url);
        Assert.Equal(ProductAudience.Women, (await db.Products.SingleAsync(x => x.Id == firstId, cancellationToken)).Audience);
        Assert.Equal(ProductAudience.Women, (await db.Products.SingleAsync(x => x.Id == secondId, cancellationToken)).Audience);
        Assert.Equal("Custom shirt", (await db.Products.SingleAsync(x => x.Id == firstId, cancellationToken)).Name);
    }

    [Fact]
    public async Task DatabaseRejectsDuplicateVariantsAndNegativeStock()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(cancellationToken);
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options;
        await using var db = new ApplicationDbContext(options);
        await db.Database.EnsureCreatedAsync(cancellationToken);
        var product = Product.Create("Shirt", "Description", 10m);
        db.Products.Add(product);
        db.ProductVariants.Add(ProductVariant.Create(product.Id, "M", "Black", 2));
        await db.SaveChangesAsync(cancellationToken);

        await Assert.ThrowsAsync<SqliteException>(() => db.Database.ExecuteSqlAsync(
            $"UPDATE Products SET Price = {-1} WHERE Id = {product.Id}",
            cancellationToken));
        await Assert.ThrowsAsync<SqliteException>(() => db.Database.ExecuteSqlAsync(
            $"UPDATE ProductVariants SET StockQuantity = {-1} WHERE ProductId = {product.Id}",
            cancellationToken));
        db.ProductVariants.Add(ProductVariant.Create(product.Id, "M", "Black", 3));
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(cancellationToken));
    }
}
