namespace ECommerce.Infrastructure;

using ECommerce.Domain.Products;
using Microsoft.EntityFrameworkCore;

public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options) { }

    public DbSet<Product> Products => Set<Product>();

    public DbSet<Category> Categories => Set<Category>();

    public DbSet<ProductVariant> ProductVariants => Set<ProductVariant>();

    public DbSet<ProductImage> ProductImages => Set<ProductImage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Category>(category =>
        {
            category.ToTable("Categories");
            category.Property(x => x.Name).HasMaxLength(120).IsRequired();
            category.HasIndex(x => x.Name).IsUnique();
        });

        modelBuilder.Entity<Product>(product =>
        {
            product.ToTable(
                "Products",
                table =>
                {
                    table.HasCheckConstraint("CK_Products_Price_NonNegative", "[Price] >= 0");
                    table.HasCheckConstraint("CK_Products_Audience", "[Audience] IS NULL OR [Audience] IN (1, 2, 3, 4)");
                });
            product.Property(x => x.Price).HasPrecision(18, 2);
            product.HasOne<Category>()
                .WithMany()
                .HasForeignKey(x => x.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ProductVariant>(variant =>
        {
            variant.ToTable(
                "ProductVariants",
                table => table.HasCheckConstraint("CK_ProductVariants_StockQuantity_NonNegative", "[StockQuantity] >= 0"));
            variant.Property(x => x.Size).HasMaxLength(50).IsRequired();
            variant.Property(x => x.Color).HasMaxLength(50).IsRequired();
            variant.HasIndex(x => new { x.ProductId, x.Size, x.Color }).IsUnique();
            variant.HasOne<Product>()
                .WithMany()
                .HasForeignKey(x => x.ProductId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ProductImage>(image =>
        {
            image.ToTable(
                "ProductImages",
                table => table.HasCheckConstraint("CK_ProductImages_SortOrder_NonNegative", "[SortOrder] >= 0"));
            image.Property(x => x.Url).HasMaxLength(2048).IsRequired();
            image.Property(x => x.AltText).HasMaxLength(250).IsRequired();
            image.HasIndex(x => new { x.ProductId, x.SortOrder }).IsUnique();
            image.HasOne<Product>()
                .WithMany()
                .HasForeignKey(x => x.ProductId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        base.OnModelCreating(modelBuilder);
    }
}
