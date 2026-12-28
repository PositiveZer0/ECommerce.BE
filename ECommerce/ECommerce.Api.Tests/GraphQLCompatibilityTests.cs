namespace ECommerce.Api.Tests;

using System.Text.Json;
using ECommerce.Api.GraphQL;
using ECommerce.Application.Extensions;
using ECommerce.Application.Repositories;
using ECommerce.Domain.Products;
using ECommerce.Infrastructure;
using ECommerce.Infrastructure.Repositories;
using HotChocolate;
using HotChocolate.Execution;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

public class GraphQLCompatibilityTests
{
    [Fact]
    public async Task ProductsQueryReturnsTheExistingConnectionShape()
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
              products(first: 10, where: { name: { eq: "Shirt" } }, order: { name: ASC }) {
                nodes { id name description price }
                pageInfo { hasNextPage }
              }
            }
            """, cancellationToken);

        using var json = JsonDocument.Parse(result.ToJson());
        Assert.False(json.RootElement.TryGetProperty("errors", out _), result.ToJson());
        var products = json.RootElement.GetProperty("data").GetProperty("products");
        var product = Assert.Single(products.GetProperty("nodes").EnumerateArray());
        Assert.Equal("Shirt", product.GetProperty("name").GetString());
        Assert.Equal("Cotton shirt", product.GetProperty("description").GetString());
        Assert.Equal(25m, product.GetProperty("price").GetDecimal());
        Assert.False(products.GetProperty("pageInfo").GetProperty("hasNextPage").GetBoolean());

        var audienceResult = await executor.ExecuteAsync("""
            query {
              products(where: { audience: { eq: WOMEN } }) {
                nodes { audience }
              }
            }
            """, cancellationToken);

        using var audienceJson = JsonDocument.Parse(audienceResult.ToJson());
        Assert.False(audienceJson.RootElement.TryGetProperty("errors", out _), audienceResult.ToJson());
        var audienceNodes = audienceJson.RootElement.GetProperty("data").GetProperty("products").GetProperty("nodes");
        Assert.Equal("WOMEN", Assert.Single(audienceNodes.EnumerateArray()).GetProperty("audience").GetString());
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

    private static ServiceProvider CreateServices(SqliteConnection connection)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(connection));
        services.AddScoped<IProductRepository, ProductRepository>();
        services.RegisterApplication();
        services.AddStoreGraphQL();

        return services.BuildServiceProvider();
    }
}
