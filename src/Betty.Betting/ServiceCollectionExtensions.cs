using Betty.Betting.Configuration;
using Betty.Betting.Internal;
using Betty.Betting.Rules;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Betty.Betting;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddBetting(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddLogging();

        services.AddOptions<BettingOptions>()
            .Bind(configuration.GetSection(BettingOptions.SectionName))
            .Validate(options => options.OutboxRetryInterval > TimeSpan.Zero, "Betting: OutboxRetryInterval must be longer than zero.")
            .ValidateOnStart();
        services.TryAddSingleton(TimeProvider.System);

        services.AddSingleton<IBetStore, InMemoryBetStore>();
        services.AddSingleton<BettingOutbox>();
        services.AddSingleton<IBettingService, BettingService>();

        // always on: sends the events that could not be sent the first time
        services.AddHostedService<BettingOutboxRetry>();

        return services;
    }

    // Rules are asked in the order they were added.
    public static IServiceCollection AddBetRule<TRule>(this IServiceCollection services)
        where TRule : class, IBetRule
    {
        services.AddSingleton<IBetRule, TRule>();

        return services;
    }
}
