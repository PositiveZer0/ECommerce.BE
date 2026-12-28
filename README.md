# ECommerce backend

ASP.NET Core GraphQL API for the clothing store graduation project. The solution uses .NET 11, Hot Chocolate, Entity Framework Core, SQL Server, and MediatR. It currently provides product querying and a product mutation; the frontend still uses mock data and is not connected to this API.

## Prerequisites

- [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0) (or a compatible installed SDK that can build and run `net11.0` projects).
- An accessible SQL Server instance and a database account with permission to create the database and apply migrations. SQL Server Express or LocalDB can be used for local development if configured on your machine.
- Git, if cloning the repository.

MediatR 15 has licensing terms that differ from the previously used MediatR 12. Review [the publisher's licensing information](https://luckypennysoftware.com/faq) for your use case and configure a license key if applicable. Never commit a key to source control.

Verify the SDK with `dotnet --list-sdks`. The commands below use PowerShell on Windows and start from the repository root.

## Configure the database

The API reads the `ConnectionStrings:DefaultConnection` configuration value. It is not supplied in the checked-in `appsettings.json`. Set it with .NET user secrets, substituting a connection string suitable for your own SQL Server instance:

```powershell
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost;Database=ECommerce;Trusted_Connection=True;TrustServerCertificate=True" --project .\ECommerce\ECommerce.Api\ECommerce.Api.csproj
```

The example assumes SQL Server is running locally and Windows authentication is enabled. For SQL Server Express, LocalDB, or another instance, adjust `Server` and the authentication settings. User secrets are stored outside the repository and are intended for local development.

For environments where user secrets are not available, supply the same configuration through an environment variable. For example, in PowerShell, set it for the current session before starting the API:

```powershell
$env:ConnectionStrings__DefaultConnection = "Server=localhost;Database=ECommerce;Trusted_Connection=True;TrustServerCertificate=True"
```

The double underscore represents `:` in the configuration key. Environment variables override user secrets when both are set. Store credentials outside source control and use the hosting environment's secret management for deployed applications.

## Run locally

```powershell
dotnet restore .\ECommerce\ECommerce.sln
dotnet run --project .\ECommerce\ECommerce.Api\ECommerce.Api.csproj --launch-profile http
```

The HTTP profile listens on <http://localhost:5245>. Open <http://localhost:5245/graphql> to explore and execute GraphQL operations. The health-style endpoint is <http://localhost:5245/ping>. Press `Ctrl+C` to stop the API. The `https` launch profile also exposes `https://localhost:7266`; a trusted development certificate may be needed.

The API applies EF Core migrations when it starts, so SQL Server must be running and reachable before startup. The catalog migration preserves existing products with no category. It also requires existing product prices to be non-negative; correct any negative prices before applying it. The mutation currently creates a new product each time, despite its upsert name.

## Query products

Products use offset pagination. `skip` is the number of matching products to skip and `take` is the maximum number to return. The default page size is 20 and the maximum is 100. Clients should use a non-negative `skip` and a positive `take`.

Page sizes and `totalCount` are configured globally for paginated fields. Add `[UseOffsetPaging]` to each query that should use offset pagination; the global options do not paginate fields automatically. The maximum page size is enforced by Hot Chocolate, but invalid negative offsets and non-positive page sizes are not explicitly validated by the application.

```graphql
query {
  products(skip: 0, take: 12, order: { id: ASC }) {
    items {
      id
      name
      price
      audience
    }
    totalCount
    pageInfo {
      hasNextPage
      hasPreviousPage
    }
  }
}
```

`totalCount` reflects the filtered result before pagination. Products are ordered by ID by default; when providing a different sort, include a unique tie-breaker to keep the order predictable. Adding or removing products between requests can still shift offset pages.

This replaces cursor pagination: existing clients must change `first`/`after` and `nodes`/`edges` to `skip`/`take` and `items`.

## Sample catalog

The database starts without sample products. To add a small Bulgarian catalog for local development, run this from the repository root:

```powershell
dotnet run --project .\ECommerce\ECommerce.Api\ECommerce.Api.csproj --launch-profile http -- --seed-catalog
```

The command applies migrations, adds missing sample categories, women’s and men’s products, clothing and shoe variants, and image references, and then exits. It is restricted to the Development environment. Re-running it does not duplicate records or overwrite custom product details, stock, or image URLs. For the original sample records, it fills a missing audience and replaces the known `example.com` placeholder image URLs with local image paths.

The image paths, such as `/images/products/women-tshirt.jpg`, are served by the **frontend**, not the API. Run the UI and resolve them against its origin (normally `http://localhost:5173`). The photo files and their credits are in the UI repository. The frontend currently displays matching mock products; it does not yet load the seeded data from GraphQL.

Prices are shared by all variants of a product, stored in EUR with two decimal places. Each size/color variant has its own stock quantity. Existing products can have no audience; new sample products are marked for women or men. The existing GraphQL product mutation does not yet create categories, variants, or images; dedicated catalog operations are future work.

## Checks

From the repository root, build the solution with:

```powershell
dotnet build .\ECommerce\ECommerce.sln
```

On Windows, stop a running API first if the build reports that its output files are locked.

Run the backend tests with:

```powershell
dotnet test .\ECommerce\ECommerce.sln
```

The GraphQL and catalog tests use an isolated in-memory SQLite database; they do not require or modify the SQL Server database. They cover existing product operations, catalog constraints, and repeatable seeding but do not replace testing migrations against SQL Server.

## Project layout

- `ECommerce/ECommerce.Api/` — API setup and GraphQL types.
- `ECommerce/ECommerce.Api.Tests/` — GraphQL compatibility tests.
- `ECommerce/ECommerce.Application/` — application commands, queries, and repository contracts.
- `ECommerce/ECommerce.Domain/` — domain models.
- `ECommerce/ECommerce.Infrastructure/` — SQL Server context, repository, and migrations.

The related frontend is in the separate [ECommerce.UI repository](https://github.com/PositiveZer0/ECommerce.UI).
