using Betty.Wallet.Events;

namespace Betty.Wallet.Tests.Helpers;

//remembers everything the wallet announced, so tests can check it
internal sealed class RecordingWalletEvents : IWalletEventSink
{
    private readonly Lock _gate = new();
    private readonly List<object> _events = new();

    public IReadOnlyList<object> Events
    {
        get
        {
            lock (_gate)
            {
                return _events.ToList();
            }
        }
    }

    public Task PublishAsync(FundsCredited @event, CancellationToken cancellationToken = default)
    {
        return Remember(@event);
    }

    public Task PublishAsync(FundsDebited @event, CancellationToken cancellationToken = default)
    {
        return Remember(@event);
    }

    //the wallet announces from many threads in the tests that hammer it
    private Task Remember(object @event)
    {
        lock (_gate)
        {
            _events.Add(@event);
        }

        return Task.CompletedTask;
    }
}
