using ECommerce.Api.GraphQL;
using ECommerce.Application.Extensions;
using ECommerce.Application.Repositories;
using ECommerce.Infrastructure;
using ECommerce.Infrastructure.Persistence;
using ECommerce.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;

var seedCatalog = args.Contains("--seed-catalog", StringComparer.Ordinal);
var applicationArgs = args.Where(arg => arg != "--seed-catalog").ToArray();
var builder = WebApplication.CreateBuilder(applicationArgs);

var services = builder.Services;

// Infrastructure
services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// Application
services.RegisterApplication();

services.AddScoped<IProductRepository, ProductRepository>();

// Api
builder.Services
    .AddOpenApi()
    .AddStoreGraphQL();

var app = builder.Build();

if (seedCatalog && !app.Environment.IsDevelopment())
{
    throw new InvalidOperationException("Sample catalog data can only be seeded in Development.");
}

using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    dbContext.Database.Migrate(); // Create database and apply migrations if necessary

    if (seedCatalog)
    {
        await CatalogSeeder.SeedAsync(dbContext);
    }
}

if (seedCatalog)
{
    return;
}

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.MapGraphQL();

app.MapGet("/ping", () =>
{
    return $"Ping {DateTime.UtcNow}";
})
.WithName("Ping");

app.Run();
