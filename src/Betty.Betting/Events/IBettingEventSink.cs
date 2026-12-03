namespace Betty.Betting.Events;

public interface IBettingEventSink
{
    Task PublishAsync(BetPlaced @event, CancellationToken cancellationToken = default);

    Task PublishAsync(BetSettled @event, CancellationToken cancellationToken = default);
}
