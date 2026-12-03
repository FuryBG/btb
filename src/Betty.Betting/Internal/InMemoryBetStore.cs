namespace Betty.Betting.Internal;

internal sealed class InMemoryBetStore : IBetStore
{
    private readonly Lock _gate = new();

    // like a table with the bet id as its primary key
    private readonly Dictionary<Guid, Bet> _bets = new();

    // the outbox: the events that are still owed, in the order they were recorded
    private readonly List<object> _unannounced = new();

    public Task<bool> TryAddAsync(Bet bet, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            // false when the request id is already there, like an insert that fails on a unique index
            if (_bets.Values.Any(existing => existing.RequestId == bet.RequestId))
            {
                return Task.FromResult(false);
            }

            _bets.Add(bet.Id, bet);

            return Task.FromResult(true);
        }
    }

    public Task UpdateAsync(Bet bet, object? unannouncedEvent = null, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            // the bet and its place in the outbox change under one lock: that is the atomic step
            _bets[bet.Id] = bet;

            if (unannouncedEvent is not null)
            {
                _unannounced.Add(unannouncedEvent);
            }
        }

        return Task.CompletedTask;
    }

    public Task RemoveAsync(Guid betId, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            _bets.Remove(betId);
        }

        return Task.CompletedTask;
    }

    public Task<Bet?> FindByRequestAsync(Guid requestId, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            var bet = _bets.Values.FirstOrDefault(bet => bet.RequestId == requestId);

            return Task.FromResult(bet);
        }
    }

    public Task AddUnannouncedAsync(object unannouncedEvent, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            _unannounced.Add(unannouncedEvent);
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<object>> GetUnannouncedAsync(CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            // a copy, so the caller can go through it while the list changes
            IReadOnlyList<object> unannounced = _unannounced.ToList();

            return Task.FromResult(unannounced);
        }
    }

    public Task MarkAnnouncedAsync(object unannouncedEvent, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            _unannounced.Remove(unannouncedEvent);
        }

        return Task.CompletedTask;
    }
}
