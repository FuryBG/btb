using Betty.Game.Configuration;
using Betty.Game.Tests.Helpers;

namespace Betty.Game.Tests;

public class SlotGameTests
{

    [Theory]
    [InlineData(0.99)]
    [InlineData(10.01)]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Play_OutsideLimits_IsRejected(decimal stake)
    {
        var game = TestOptions.CreateGame(new FixedRandomSource());

        var result = await game.PlayAsync(stake);

        Assert.False(result.IsPlayed);
        Assert.Null(result.Outcome);
        Assert.Equal(PlayRejection.StakeOutOfRange, result.Rejection);
        Assert.Equal(PlayRejection.StakeOutOfRange, game.CheckStake(stake));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(10)]
    public async Task Play_AtLimits_IsAccepted(decimal stake)
    {
        var game = TestOptions.CreateGame(new FixedRandomSource(0.3));

        var result = await game.PlayAsync(stake);

        Assert.True(result.IsPlayed);
        Assert.Null(result.Rejection);
        Assert.Equal(stake, result.Outcome.Stake);
    }

    [Fact]
    public async Task Play_MoreThanTwoDecimals_IsRejected()
    {
        var game = TestOptions.CreateGame(new FixedRandomSource());

        var result = await game.PlayAsync(1.005m);

        Assert.Equal(PlayRejection.TooManyDecimalPlaces, result.Rejection);
        Assert.Equal(PlayRejection.TooManyDecimalPlaces, game.CheckStake(1.005m));
    }

    [Fact]
    public void CheckStake_ValidStake_ReturnsNothing_AndDoesNotPlay()
    {
        //no random values are prepared, so playing a round would fail
        var game = TestOptions.CreateGame(new FixedRandomSource());

        Assert.Null(game.CheckStake(5m));
    }

    [Fact]
    public async Task Play_LosingRoll_PaysNothing()
    {
        var game = TestOptions.CreateGame(new FixedRandomSource(0.3));

        var result = await game.PlayAsync(5m);

        Assert.False(result.Outcome!.IsWin);
        Assert.Equal(0m, result.Outcome.WinAmount);
    }

    [Fact]
    public async Task Play_SmallWin_PaysStakeTimesMultiplier()
    {
        //0.6 -> small win, 0.5 -> halfway from 0x to 2x = 1x
        var game = TestOptions.CreateGame(new FixedRandomSource(0.6, 0.5));

        var result = await game.PlayAsync(5m);

        Assert.True(result.Outcome!.IsWin);
        Assert.Equal(5m, result.Outcome.WinAmount);
    }

    [Fact]
    public async Task Play_RollExactlyAtLoseChance_IsSmallWin()
    {
        //0.5 is not below 0.5, so it falls into the small win band; 0.25 -> 0.5x
        var game = TestOptions.CreateGame(new FixedRandomSource(0.5, 0.25));

        var result = await game.PlayAsync(10m);

        Assert.Equal(5m, result.Outcome!.WinAmount);
    }

    [Fact]
    public async Task Play_WinIsRoundedToCents()
    {
        //0.3333 of the way from 0x to 2x = 0.6666x -> $0.6666 -> $0.67
        var game = TestOptions.CreateGame(new FixedRandomSource(0.6, 0.3333));

        var result = await game.PlayAsync(1m);

        Assert.Equal(0.67m, result.Outcome!.WinAmount);
    }

    [Fact]
    public async Task Play_WinThatRoundsToZero_PaysOneCent()
    {
        //multiplier 0x would pay $0.00, but a win always pays at least $0.01
        var game = TestOptions.CreateGame(new FixedRandomSource(0.6, 0.0));

        var result = await game.PlayAsync(1m);

        Assert.True(result.Outcome!.IsWin);
        Assert.Equal(0.01m, result.Outcome.WinAmount);
    }

    [Fact]
    public async Task AGameOfWholeTokens_TakesAndPaysNoFractions()
    {
        //a casino that plays with tokens: no decimal places, so the smallest win is one token
        var tokens = new SlotGameOptions { MinBet = 1m, MaxBet = 10m, DecimalPlaces = 0, PayoutTiers = TestOptions.StandardTiers };

        //a small win with multiplier 0.75: 5 tokens x 0.75 = 3.75, paid as 4
        var game = TestOptions.CreateGame(new FixedRandomSource(0.6, 0.375), tokens);
        var result = await game.PlayAsync(5m);

        Assert.Equal(4m, result.Outcome!.WinAmount);
        Assert.Equal(PlayRejection.TooManyDecimalPlaces, game.CheckStake(2.5m));

        //a win that would round to nothing pays one token
        var smallestWin = await TestOptions.CreateGame(new FixedRandomSource(0.6, 0.0), tokens).PlayAsync(1m);
        Assert.Equal(1m, smallestWin.Outcome!.WinAmount);
    }

    [Fact]
    public async Task ManyRounds_FollowTheConfiguredChancesAndMultipliers()
    {
        const int rounds = 100_000;
        const decimal stake = 10m;

        var game = TestOptions.CreateGame(new SeededRandomSource(20260115));
        var wins = new List<decimal>();

        for (var i = 0; i < rounds; i++)
        {
            var result = await game.PlayAsync(stake);
            wins.Add(result.Outcome!.WinAmount);
        }

        //a loss pays nothing, a small win pays up to x2, a big win pays from x2 to x10
        var losses = wins.Count(win => win == 0m);
        var smallWins = wins.Count(win => win > 0m && win < stake * 2);
        var bigWins = wins.Count(win => win >= stake * 2);

        //50% / 40% / 10%, give or take one percent
        Assert.InRange(losses, rounds * 0.49, rounds * 0.51);
        Assert.InRange(smallWins, rounds * 0.39, rounds * 0.41);
        Assert.InRange(bigWins, rounds * 0.09, rounds * 0.11);
        Assert.All(wins, win => Assert.InRange(win, 0m, stake * 10));
    }
}
