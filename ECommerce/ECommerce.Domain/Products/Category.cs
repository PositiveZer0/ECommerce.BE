namespace ECommerce.Domain.Products;

public class Category
{
    private Category() { }

    public Guid Id { get; private set; }

    public string Name { get; private set; } = default!;

    public static Category Create(string name, Guid? id = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        name = name.Trim();

        if (name.Length > 120)
        {
            throw new ArgumentException("Category name cannot exceed 120 characters.", nameof(name));
        }

        return new Category { Id = id ?? Guid.NewGuid(), Name = name };
    }
}
