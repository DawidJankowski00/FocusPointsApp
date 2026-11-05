using FocusPoints.Api.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace FocusPoints.Api.Data;

public static class StorageRegistration
{
    public static IServiceCollection AddFocusStorage(this IServiceCollection services, IConfiguration configuration)
    {
        var provider = configuration.GetSection(StorageOptions.SectionName)[nameof(StorageOptions.Provider)];

        if (string.Equals(provider, StorageOptions.Cosmos, StringComparison.Ordinal))
        {
            services.AddSingleton<CosmosInitializer>();
            services.AddSingleton<IHostedService>(sp => sp.GetRequiredService<CosmosInitializer>());
            services.AddSingleton<IUserDataRepository, CosmosUserDataRepository>();
        }
        else
        {
            services.AddSingleton<IUserDataRepository, InMemoryUserDataRepository>();
        }

        return services;
    }
}
