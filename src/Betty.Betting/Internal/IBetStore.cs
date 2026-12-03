namespace Betty.Betting.Internal;

// Where the bets are kept (in a database: a Bets table with the bet id as its primary key and a unique index on the request id).
internal interface IBetStore
{
    // Adds the bet only if no bet with this request id exists yet; the check and the add are one atomic step.
    Task<bool> TryAddAsync(Bet bet, CancellationToken cancellationToken = default);

    // Saves the changed bet. When an event is given, it is recorded as owed in the same atomic step (the outbox).
    Task UpdateAsync(Bet bet, object? unannouncedEvent = null, CancellationToken cancellationToken = default);

    Task RemoveAsync(Guid betId, CancellationToken cancellationToken = default);

    Task<Bet?> FindByRequestAsync(Guid requestId, CancellationToken cancellationToken = default);

    // the outbox: an owed event is a BetPlaced or a BetSettled
    Task AddUnannouncedAsync(object unannouncedEvent, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<object>> GetUnannouncedAsync(CancellationToken cancellationToken = default);

    Task MarkAnnouncedAsync(object unannouncedEvent, CancellationToken cancellationToken = default);
}
