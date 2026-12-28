namespace ECommerce.Api.Tests;

using System.Text.Json;
using ECommerce.Api.GraphQL;
using ECommerce.Api.GraphQL.Queries;
using ECommerce.Application.Extensions;
using ECommerce.Application.Repositories;
using ECommerce.Domain.Products;
using ECommerce.Infrastructure;
using ECommerce.Infrastructure.Repositories;
using HotChocolate;
using HotChocolate.Execution;
using HotChocolate.Types;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

public class GraphQLCompatibilityTests
{
    [Fact]
    public async Task GlobalPagingOptionsApplyToAnotherOffsetField()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(cancellationToken);
        await using var services = CreateServices(connection, includeTestOffsetField: true);
        var executor = await services.GetRequestExecutorAsync(cancellationToken: cancellationToken);

        var result = await executor.ExecuteAsync("""
            query {
              sampleNumbers {
                items
                totalCount
                pageInfo { hasNextPage }
              }
            }
            """, cancellationToken);

        using var json = JsonDocument.Parse(result.ToJson());
        Assert.False(json.RootElement.TryGetProperty("errors", out _), result.ToJson());
        var numbers = json.RootElement.GetProperty("data").GetProperty("sampleNumbers");
        Assert.Equal(20, numbers.GetProperty("items").GetArrayLength());
        Assert.Equal(25, numbers.GetProperty("totalCount").GetInt32());
        Assert.True(numbers.GetProperty("pageInfo").GetProperty("hasNextPage").GetBoolean());

        var invalidResult = await executor.ExecuteAsync("""
            query { sampleNumbers(take: 101) { items } }
            """, cancellationToken);

        using var invalidJson = JsonDocument.Parse(invalidResult.ToJson());
        Assert.True(invalidJson.RootElement.TryGetProperty("errors", out var errors), invalidResult.ToJson());
        Assert.NotEmpty(errors.EnumerateArray());
    }

    [Fact]
    public async Task ProductsQueryReturnsAnOffsetPage()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(cancellationToken);
        await using var services = CreateServices(connection);
        await using (var scope = services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await db.Database.EnsureCreatedAsync(cancellationToken);
            db.Products.Add(Product.Create("Shirt", "Cotton shirt", 25m, audience: ProductAudience.Women));
            await db.SaveChangesAsync(cancellationToken);
        }

        var executor = await services.GetRequestExecutorAsync(cancellationToken: cancellationToken);
        var result = await executor.ExecuteAsync("""
            query {
              products(skip: 0, take: 10, where: { name: { eq: "Shirt" } }, order: { name: ASC }) {
                items { id name description price }
                totalCount
                pageInfo { hasNextPage hasPreviousPage }
              }
            }
            """, cancellationToken);

        using var json = JsonDocument.Parse(result.ToJson());
        Assert.False(json.RootElement.TryGetProperty("errors", out _), result.ToJson());
        var products = json.RootElement.GetProperty("data").GetProperty("products");
        var product = Assert.Single(products.GetProperty("items").EnumerateArray());
        Assert.Equal("Shirt", product.GetProperty("name").GetString());
        Assert.Equal("Cotton shirt", product.GetProperty("description").GetString());
        Assert.Equal(25m, product.GetProperty("price").GetDecimal());
        Assert.Equal(1, products.GetProperty("totalCount").GetInt32());
        Assert.False(products.GetProperty("pageInfo").GetProperty("hasNextPage").GetBoolean());
        Assert.False(products.GetProperty("pageInfo").GetProperty("hasPreviousPage").GetBoolean());

        var audienceResult = await executor.ExecuteAsync("""
            query {
              products(where: { audience: { eq: WOMEN } }) {
                items { audience }
              }
            }
            """, cancellationToken);

        using var audienceJson = JsonDocument.Parse(audienceResult.ToJson());
        Assert.False(audienceJson.RootElement.TryGetProperty("errors", out _), audienceResult.ToJson());
        var audienceItems = audienceJson.RootElement.GetProperty("data").GetProperty("products").GetProperty("items");
        Assert.Equal("WOMEN", Assert.Single(audienceItems.EnumerateArray()).GetProperty("audience").GetString());
    }

    [Fact]
    public async Task OffsetPagingUsesDefaultPageSizeWhenTakeIsOmitted()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(cancellationToken);
        await using var services = CreateServices(connection);
        await using (var scope = services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await db.Database.EnsureCreatedAsync(cancellationToken);
            db.Products.AddRange(Enumerable.Range(1, 25).Select(index => Product.Create($"Product {index}", "Description", 10m)));
            await db.SaveChangesAsync(cancellationToken);
        }

        var executor = await services.GetRequestExecutorAsync(cancellationToken: cancellationToken);
        var result = await executor.ExecuteAsync("""
            query {
              products {
                items { id }
                totalCount
                pageInfo { hasNextPage }
              }
            }
            """, cancellationToken);

        using var json = JsonDocument.Parse(result.ToJson());
        Assert.False(json.RootElement.TryGetProperty("errors", out _), result.ToJson());
        var products = json.RootElement.GetProperty("data").GetProperty("products");
        Assert.Equal(20, products.GetProperty("items").GetArrayLength());
        Assert.Equal(25, products.GetProperty("totalCount").GetInt32());
        Assert.True(products.GetProperty("pageInfo").GetProperty("hasNextPage").GetBoolean());
    }

    [Fact]
    public async Task OffsetPagingFiltersAndSortsBeforeTakingThePage()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(cancellationToken);
        await using var services = CreateServices(connection);
        await using (var scope = services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await db.Database.EnsureCreatedAsync(cancellationToken);
            db.Products.AddRange(
                Product.Create("Charlie", "Description", 10m, audience: ProductAudience.Women),
                Product.Create("Alpha", "Description", 10m, audience: ProductAudience.Women),
                Product.Create("Bravo", "Description", 10m, audience: ProductAudience.Women),
                Product.Create("Other", "Description", 10m, audience: ProductAudience.Men));
            await db.SaveChangesAsync(cancellationToken);
        }

        var executor = await services.GetRequestExecutorAsync(cancellationToken: cancellationToken);
        var result = await executor.ExecuteAsync("""
            query {
              products(skip: 1, take: 1, where: { audience: { eq: WOMEN } }, order: { name: ASC }) {
                items { name }
                totalCount
                pageInfo { hasNextPage hasPreviousPage }
              }
            }
            """, cancellationToken);

        using var json = JsonDocument.Parse(result.ToJson());
        Assert.False(json.RootElement.TryGetProperty("errors", out _), result.ToJson());
        var products = json.RootElement.GetProperty("data").GetProperty("products");
        Assert.Equal("Bravo", Assert.Single(products.GetProperty("items").EnumerateArray()).GetProperty("name").GetString());
        Assert.Equal(3, products.GetProperty("totalCount").GetInt32());
        Assert.True(products.GetProperty("pageInfo").GetProperty("hasNextPage").GetBoolean());
        Assert.True(products.GetProperty("pageInfo").GetProperty("hasPreviousPage").GetBoolean());

        var emptyResult = await executor.ExecuteAsync("""
            query {
              products(skip: 10, take: 2, where: { audience: { eq: WOMEN } }, order: { name: ASC }) {
                items { name }
                totalCount
                pageInfo { hasNextPage }
              }
            }
            """, cancellationToken);

        using var emptyJson = JsonDocument.Parse(emptyResult.ToJson());
        Assert.False(emptyJson.RootElement.TryGetProperty("errors", out _), emptyResult.ToJson());
        var emptyProducts = emptyJson.RootElement.GetProperty("data").GetProperty("products");
        Assert.Empty(emptyProducts.GetProperty("items").EnumerateArray());
        Assert.Equal(3, emptyProducts.GetProperty("totalCount").GetInt32());
        Assert.False(emptyProducts.GetProperty("pageInfo").GetProperty("hasNextPage").GetBoolean());
    }

    [Fact]
    public async Task OffsetPagingWithoutExplicitSortUsesProductIdOrder()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(cancellationToken);
        await using var services = CreateServices(connection);
        var firstId = new Guid("00000000-0000-0000-0000-000000000001");
        var secondId = new Guid("00000000-0000-0000-0000-000000000002");

        await using (var scope = services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await db.Database.EnsureCreatedAsync(cancellationToken);
            db.Products.AddRange(
                Product.Create("Second", "Description", 10m, id: secondId),
                Product.Create("First", "Description", 10m, id: firstId));
            await db.SaveChangesAsync(cancellationToken);
        }

        var executor = await services.GetRequestExecutorAsync(cancellationToken: cancellationToken);
        var result = await executor.ExecuteAsync("""
            query {
              first: products(skip: 0, take: 1) { items { id } }
              second: products(skip: 1, take: 1) { items { id } }
            }
            """, cancellationToken);

        using var json = JsonDocument.Parse(result.ToJson());
        Assert.False(json.RootElement.TryGetProperty("errors", out _), result.ToJson());
        var data = json.RootElement.GetProperty("data");
        var first = Assert.Single(data.GetProperty("first").GetProperty("items").EnumerateArray());
        var second = Assert.Single(data.GetProperty("second").GetProperty("items").EnumerateArray());
        Assert.Equal(firstId.ToString(), first.GetProperty("id").GetString());
        Assert.Equal(secondId.ToString(), second.GetProperty("id").GetString());
    }

    [Fact]
    public async Task OffsetPagingRejectsPagesLargerThanTheMaximum()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(cancellationToken);
        await using var services = CreateServices(connection);
        await using (var scope = services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await db.Database.EnsureCreatedAsync(cancellationToken);
        }

        var executor = await services.GetRequestExecutorAsync(cancellationToken: cancellationToken);
        const string query = "query { products(skip: 0, take: 101) { items { id } } }";
        var result = await executor.ExecuteAsync(query, cancellationToken);

        using var json = JsonDocument.Parse(result.ToJson());
        Assert.True(json.RootElement.TryGetProperty("errors", out var errors), result.ToJson());
        Assert.NotEmpty(errors.EnumerateArray());
    }

    [Fact]
    public async Task InvalidMutationInputReturnsErrorsWithoutWriting()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(cancellationToken);
        await using var services = CreateServices(connection);
        await using (var scope = services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await db.Database.EnsureCreatedAsync(cancellationToken);
        }

        var executor = await services.GetRequestExecutorAsync(cancellationToken: cancellationToken);
        var result = await executor.ExecuteAsync("""
            mutation {
              upsertProduct(input: { name: "Shirt", description: "Cotton shirt", price: "invalid" }) {
                id
              }
            }
            """, cancellationToken);

        using var json = JsonDocument.Parse(result.ToJson());
        Assert.True(json.RootElement.TryGetProperty("errors", out var errors));
        Assert.NotEmpty(errors.EnumerateArray());
        await using var verificationScope = services.CreateAsyncScope();
        var verificationDb = verificationScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Equal(0, await verificationDb.Products.CountAsync(cancellationToken));
    }

    [Fact]
    public async Task UpsertMutationPreservesInputAndPayloadShape()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(cancellationToken);
        await using var services = CreateServices(connection);
        await using (var scope = services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await db.Database.EnsureCreatedAsync(cancellationToken);
        }

        var executor = await services.GetRequestExecutorAsync(cancellationToken: cancellationToken);
        var result = await executor.ExecuteAsync("""
            mutation {
              upsertProduct(input: { name: "Shirt", description: "Cotton shirt", price: 25.0 }) {
                id name description price
              }
            }
            """, cancellationToken);

        using var json = JsonDocument.Parse(result.ToJson());
        Assert.False(json.RootElement.TryGetProperty("errors", out _), result.ToJson());
        var product = json.RootElement.GetProperty("data").GetProperty("upsertProduct");
        Assert.True(Guid.TryParse(product.GetProperty("id").GetString(), out _));
        Assert.Equal("Shirt", product.GetProperty("name").GetString());
        Assert.Equal("Cotton shirt", product.GetProperty("description").GetString());
        Assert.Equal(25m, product.GetProperty("price").GetDecimal());
        await using var verificationScope = services.CreateAsyncScope();
        var verificationDb = verificationScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Equal(1, await verificationDb.Products.CountAsync(cancellationToken));
    }

    private static ServiceProvider CreateServices(
        SqliteConnection connection,
        bool includeTestOffsetField = false)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(connection));
        services.AddScoped<IProductRepository, ProductRepository>();
        services.RegisterApplication();
        services.AddStoreGraphQL();

        if (includeTestOffsetField)
        {
            services.AddGraphQLServer().AddTypeExtension<TestOffsetPagingQuery>();
        }

        return services.BuildServiceProvider();
    }
}

[ExtendObjectType(typeof(QueryType))]
public class TestOffsetPagingQuery
{
    [UseOffsetPaging]
    public IQueryable<int> GetSampleNumbers() => Enumerable.Range(1, 25).AsQueryable();
}
