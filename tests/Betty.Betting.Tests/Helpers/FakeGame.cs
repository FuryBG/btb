using Betty.Game;

namespace Betty.Betting.Tests.Helpers;

//stands in for a game: accepts or rejects the stake as told and always pays the same win (or breaks)
internal sealed class FakeGame : IGame
{
    private int _roundsPlayed;

    public PlayRejection? Rejection { get; set; }

    public decimal WinAmount { get; set; }

    public Exception? Failure { get; set; }

    //when set, the game accepts the stake in CheckStake and then rejects it in PlayAsync
    public bool BreaksItsPromise { get; set; }

    public int RoundsPlayed
    {
        get { return _roundsPlayed; }
    }

    public BetLimits Limits { get; } = new(1m, 10m);

    public PlayRejection? CheckStake(decimal stake)
    {
        return Rejection;
    }

    public Task<PlayResult> PlayAsync(decimal stake, CancellationToken cancellationToken = default)
    {
        if (Failure is not null)
        {
            return Task.FromException<PlayResult>(Failure);
        }

        if (BreaksItsPromise)
        {
            return Task.FromResult(PlayResult.Rejected(PlayRejection.StakeOutOfRange));
        }

        //rounds are played from many threads in the tests about many players
        Interlocked.Increment(ref _roundsPlayed);

        return Task.FromResult(PlayResult.Played(new GameOutcome(stake, WinAmount)));
    }
}
