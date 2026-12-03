using Betty.Betting.Events;

namespace Betty.Betting.Tests.Helpers;

//remembers everything betting announced, so tests can check it
internal sealed class RecordingBettingEvents : IBettingEventSink
{
    public List<object> Events { get; } = new();

    public Task PublishAsync(BetPlaced @event, CancellationToken cancellationToken = default)
    {
        Events.Add(@event);

        return Task.CompletedTask;
    }

    public Task PublishAsync(BetSettled @event, CancellationToken cancellationToken = default)
    {
        Events.Add(@event);

        return Task.CompletedTask;
    }
}
