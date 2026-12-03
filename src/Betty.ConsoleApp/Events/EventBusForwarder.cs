using Betty.Betting.Events;
using Betty.Messaging;
using Betty.Wallet.Events;

namespace Betty.ConsoleApp.Events;

internal sealed class EventBusForwarder : IWalletEventSink, IBettingEventSink
{
    private readonly IEventPublisher _publisher;

    public EventBusForwarder(IEventPublisher publisher)
    {
        _publisher = publisher;
    }

    // The wallet may send an event again. The ledger entry id is the message id, so no handler handles it twice.
    public Task PublishAsync(FundsCredited @event, CancellationToken cancellationToken = default)
    {
        return _publisher.PublishAsync(@event, messageId: @event.Entry.Id, cancellationToken);
    }

    public Task PublishAsync(FundsDebited @event, CancellationToken cancellationToken = default)
    {
        return _publisher.PublishAsync(@event, messageId: @event.Entry.Id, cancellationToken);
    }

    // The same for betting: every event has an id of its own, and that is the message id.
    public Task PublishAsync(BetPlaced @event, CancellationToken cancellationToken = default)
    {
        return _publisher.PublishAsync(@event, messageId: @event.EventId, cancellationToken);
    }

    public Task PublishAsync(BetSettled @event, CancellationToken cancellationToken = default)
    {
        return _publisher.PublishAsync(@event, messageId: @event.EventId, cancellationToken);
    }
}
