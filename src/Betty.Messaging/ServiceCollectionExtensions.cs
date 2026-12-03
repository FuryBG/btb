using Betty.Messaging.Internal;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Betty.Messaging;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddMessaging(this IServiceCollection services)
    {
        services.AddLogging();
        services.TryAddSingleton<IInbox, InMemoryInbox>();
        services.AddSingleton<IEventPublisher, InMemoryEventBus>();

        return services;
    }

    public static IServiceCollection AddEventHandler<TEvent, THandler>(this IServiceCollection services)
        where THandler : class, IEventHandler<TEvent>
    {
        services.AddSingleton<IEventHandler<TEvent>, THandler>();

        return services;
    }
}
