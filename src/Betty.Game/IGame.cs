namespace Betty.Game;

public interface IGame
{
    BetLimits Limits { get; }

    // Returns null when the stake is fine.
    PlayRejection? CheckStake(decimal stake);

    // A stake that CheckStake rejects is rejected here too.
    // A call can be cancelled until the round is decided.
    Task<PlayResult> PlayAsync(decimal stake, CancellationToken cancellationToken = default);
}
