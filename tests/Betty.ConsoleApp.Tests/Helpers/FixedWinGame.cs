using Betty.Game;

namespace Betty.ConsoleApp.Tests.Helpers;

//a game written against the public contract only: bets from $1 to $10, every round pays the same amount (0 = loss)
internal sealed class FixedWinGame : IGame
{
    private readonly decimal _winAmount;

    public FixedWinGame(decimal winAmount)
    {
        _winAmount = winAmount;
    }

    public BetLimits Limits { get; } = new(1m, 10m);

    public PlayRejection? CheckStake(decimal stake)
    {
        if (stake < Limits.MinStake || stake > Limits.MaxStake)
        {
            return PlayRejection.StakeOutOfRange;
        }

        if (decimal.Round(stake, 2) != stake)
        {
            return PlayRejection.TooManyDecimalPlaces;
        }

        return null;
    }

    public Task<PlayResult> PlayAsync(decimal stake, CancellationToken cancellationToken = default)
    {
        var rejection = CheckStake(stake);
        if (rejection is not null)
        {
            return Task.FromResult(PlayResult.Rejected(rejection.Value));
        }

        return Task.FromResult(PlayResult.Played(new GameOutcome(stake, _winAmount)));
    }
}
