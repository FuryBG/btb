using System.Collections.Concurrent;
using Betty.Betting.Events;
using Microsoft.Extensions.Logging;

namespace Betty.Betting.Internal;

// Like the wallet's outbox: an event stays owed in the bet store until every sink was told. Delivery is at least once.
internal sealed class BettingOutbox
{
    private readonly IBetStore _bets;
    private readonly IReadOnlyList<IBettingEventSink> _eventSinks;
    private readonly ILogger<BettingOutbox> _logger;

    private readonly ConcurrentDictionary<object, bool> _beingAnnounced = new();

    public BettingOutbox(IBetStore bets, IEnumerable<IBettingEventSink> eventSinks, ILogger<BettingOutbox> logger)
    {
        _bets = bets;
        _eventSinks = eventSinks.ToList();
        _logger = logger;
    }

    // Never throws and cannot be cancelled: what fails stays in the outbox.
    public async Task<bool> AnnounceAsync(object unannouncedEvent)
    {
        // one event is announced by one caller at a time: betting right after the write, or the retry, never both
        if (!_beingAnnounced.TryAdd(unannouncedEvent, true))
        {
            return false;
        }

        try
        {
            return await TellEverySinkAsync(unannouncedEvent);
        }
        finally
        {
            _beingAnnounced.TryRemove(unannouncedEvent, out _);
        }
    }

    private async Task<bool> TellEverySinkAsync(object unannouncedEvent)
    {
        var everySinkWasTold = true;

        foreach (var sink in _eventSinks)
        {
            try
            {
                await TellAsync(sink, unannouncedEvent);
            }
            catch (Exception ex)
            {
                everySinkWasTold = false;
                _logger.LogError(ex, "Event sink {Sink} failed for {Event}. It stays in the outbox.", sink.GetType().Name, unannouncedEvent);
            }
        }

        if (!everySinkWasTold)
        {
            return false;
        }

        try
        {
            await _bets.MarkAnnouncedAsync(unannouncedEvent, CancellationToken.None);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "{Event} could not be removed from the outbox. It stays there.", unannouncedEvent);

            return false;
        }

        return true;
    }

    public async Task<int> AnnouncePendingAsync(CancellationToken cancellationToken = default)
    {
        var pending = await _bets.GetUnannouncedAsync(cancellationToken);
        var announced = 0;

        foreach (var unannouncedEvent in pending)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (await AnnounceAsync(unannouncedEvent))
            {
                announced++;
            }
        }

        return announced;
    }

    // betting has two events, and the outbox holds either of them
    private static Task TellAsync(IBettingEventSink sink, object unannouncedEvent)
    {
        if (unannouncedEvent is BetPlaced betPlaced)
        {
            return sink.PublishAsync(betPlaced, CancellationToken.None);
        }

        return sink.PublishAsync((BetSettled)unannouncedEvent, CancellationToken.None);
    }
}
