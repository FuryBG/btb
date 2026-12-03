using Betty.Messaging;
using Microsoft.Extensions.Logging;

namespace Betty.ConsoleApp.Events;

internal sealed class EventLogHandler<TEvent> : IEventHandler<TEvent>
{
    private readonly ILogger<EventLogHandler<TEvent>> _logger;

    public EventLogHandler(ILogger<EventLogHandler<TEvent>> logger)
    {
        _logger = logger;
    }

    public Task HandleAsync(TEvent @event, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("{EventName}: {Event}", typeof(TEvent).Name, @event);

        return Task.CompletedTask;
    }
}
