using Betty.Game.Configuration;
using Betty.Game.Internal;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Betty.Game;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddSlotGame(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<SlotGameOptions>()
            .Bind(configuration.GetSection(SlotGameOptions.SectionName))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<SlotGameOptions>, SlotGameOptionsValidator>();

        services.TryAddSingleton<IRandomSource, SystemRandomSource>();

        services.AddSingleton<IGame, SlotGame>();

        return services;
    }
}
