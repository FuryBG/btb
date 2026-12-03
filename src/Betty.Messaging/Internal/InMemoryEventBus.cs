using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Betty.Messaging.Internal;

internal sealed class InMemoryEventBus : IEventPublisher
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IInbox _inbox;
    private readonly ILogger<InMemoryEventBus> _logger;

    public InMemoryEventBus(IServiceScopeFactory scopeFactory, IInbox inbox, ILogger<InMemoryEventBus> logger)
    {
        _scopeFactory = scopeFactory;
        _inbox = inbox;
        _logger = logger;
    }

    public async Task PublishAsync<TEvent>(TEvent @event, Guid? messageId = null, CancellationToken cancellationToken = default)
        where TEvent : notnull
    {
        // a scope per publish, so a handler may be registered with any lifetime
        await using var scope = _scopeFactory.CreateAsyncScope();

        var failures = new List<Exception>();

        foreach (var handler in scope.ServiceProvider.GetServices<IEventHandler<TEvent>>())
        {
            try
            {
                await HandleOnceAsync(handler, @event, messageId, cancellationToken);
            }
            catch (Exception ex)
            {
                // a broken subscriber must not keep the event from the others
                _logger.LogError(ex, "Handler {Handler} failed for event {Event}.", handler.GetType().Name, typeof(TEvent).Name);
                failures.Add(ex);
            }
        }

        if (failures.Count > 0)
        {
            throw new AggregateException($"{failures.Count} handler(s) failed for event {typeof(TEvent).Name}.", failures);
        }
    }

    private async Task HandleOnceAsync<TEvent>(IEventHandler<TEvent> handler, TEvent @event, Guid? messageId, CancellationToken cancellationToken)
    {
        // a message without an id is always new
        if (messageId is null)
        {
            await handler.HandleAsync(@event, cancellationToken);
            return;
        }

        var handlerName = handler.GetType().FullName ?? handler.GetType().Name;

        if (await _inbox.HasHandledAsync(handlerName, messageId.Value, cancellationToken))
        {
            return;
        }

        await handler.HandleAsync(@event, cancellationToken);
        await _inbox.MarkHandledAsync(handlerName, messageId.Value, cancellationToken);
    }
}
