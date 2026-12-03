using System.Collections.Concurrent;
using Betty.Wallet.Events;
using Betty.Wallet.Ledger;
using Microsoft.Extensions.Logging;

namespace Betty.Wallet.Internal;

internal sealed class WalletOutbox : IWalletOutbox
{
    private readonly ILedgerStore _ledgerStore;
    private readonly IReadOnlyList<IWalletEventSink> _eventSinks;
    private readonly ILogger<WalletOutbox> _logger;

    private readonly ConcurrentDictionary<Guid, bool> _beingAnnounced = new();

    public WalletOutbox(ILedgerStore ledgerStore, IEnumerable<IWalletEventSink> eventSinks, ILogger<WalletOutbox> logger)
    {
        _ledgerStore = ledgerStore;
        _eventSinks = eventSinks.ToList();
        _logger = logger;
    }

    // Never throws and cannot be cancelled: the entry is already in the ledger, and what fails stays in the outbox.
    public async Task<bool> AnnounceAsync(LedgerEntry entry)
    {
        // one entry is announced by one caller at a time: the wallet right after the write, or the retry, never both
        if (!_beingAnnounced.TryAdd(entry.Id, true))
        {
            return false;
        }

        try
        {
            return await TellEverySinkAsync(entry);
        }
        finally
        {
            _beingAnnounced.TryRemove(entry.Id, out _);
        }
    }

    private async Task<bool> TellEverySinkAsync(LedgerEntry entry)
    {
        var everySinkWasTold = true;

        foreach (var sink in _eventSinks)
        {
            try
            {
                await TellAsync(sink, entry);
            }
            catch (Exception ex)
            {
                everySinkWasTold = false;
                _logger.LogError(ex, "Event sink {Sink} failed for ledger entry {EntryId}. It stays in the outbox.", sink.GetType().Name, entry.Id);
            }
        }

        if (!everySinkWasTold)
        {
            return false;
        }

        try
        {
            await _ledgerStore.MarkAnnouncedAsync(entry, CancellationToken.None);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ledger entry {EntryId} could not be marked as announced. It stays in the outbox.", entry.Id);

            return false;
        }

        return true;
    }

    public async Task<int> AnnouncePendingAsync(CancellationToken cancellationToken = default)
    {
        var pending = await _ledgerStore.GetUnannouncedAsync(cancellationToken);
        var announced = 0;

        foreach (var entry in pending)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (await AnnounceAsync(entry))
            {
                announced++;
            }
        }

        return announced;
    }

    private static Task TellAsync(IWalletEventSink sink, LedgerEntry entry)
    {
        if (entry.Direction == EntryDirection.Credit)
        {
            return sink.PublishAsync(new FundsCredited(entry), CancellationToken.None);
        }

        return sink.PublishAsync(new FundsDebited(entry), CancellationToken.None);
    }
}
