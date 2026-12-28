namespace ECommerce.Api.GraphQL;

using ECommerce.Api.GraphQL.Mutations;
using ECommerce.Api.GraphQL.Queries;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddStoreGraphQL(this IServiceCollection services)
    {
        services
            .AddGraphQLServer()
            .AddQueryType<QueryType>()
            .AddMutationType<MutationType>()
            .ModifyPagingOptions(options =>
            {
                options.IncludeTotalCount = true;
                options.DefaultPageSize = 20;
                options.MaxPageSize = 100;
            })
            .AddProjections()
            .AddFiltering()
            .AddSorting();

        return services;
    }
}
