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
            .AddProjections()
            .AddFiltering()
            .AddSorting();

        return services;
    }
}
