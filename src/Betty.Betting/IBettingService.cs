namespace Betty.Betting;

public interface IBettingService
{
    // A bet can be cancelled until it is stored (right before the stake is taken); after that it always runs to the end.
    // The request id is the caller's own id for this call: the same request id is never played twice.
    Task<BetResult> PlaceBetAsync(Guid walletId, decimal stake, Guid requestId, CancellationToken cancellationToken = default);
}
