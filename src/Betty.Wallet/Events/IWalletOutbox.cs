namespace Betty.Wallet.Events;

// Delivery is at least once: a sink can get the same event twice, and recognises it by the ledger entry id.
public interface IWalletOutbox
{
    // Announces the events that are still owed. Returns how many entries were announced to every sink.
    Task<int> AnnouncePendingAsync(CancellationToken cancellationToken = default);
}
