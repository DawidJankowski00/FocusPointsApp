using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FocusPoints.Api.Configuration;

public static class OptionsRegistration
{
    public static IServiceCollection AddFocusOptions(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddValidated<StorageOptions>(configuration, StorageOptions.SectionName);
        services.AddValidated<CosmosOptions>(configuration, CosmosOptions.SectionName);
        services.AddValidated<AuthOptions>(configuration, AuthOptions.SectionName);
        services.AddValidated<AiEstimatorOptions>(configuration, AiEstimatorOptions.SectionName);
        services.AddValidated<SignalROptions>(configuration, SignalROptions.SectionName);
        return services;
    }

    private static void AddValidated<TOptions>(this IServiceCollection services, IConfiguration configuration, string sectionName)
        where TOptions : class =>
        services.AddOptions<TOptions>()
            .Bind(configuration.GetSection(sectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
}
