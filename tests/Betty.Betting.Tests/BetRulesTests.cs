using Betty.Betting.Internal;
using Betty.Betting.Rules;
using Betty.Betting.Tests.Helpers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Betty.Betting.Tests;

//the extension point for what differs between casinos: rules that are asked before any money moves
public class BetRulesTests
{
    private static readonly Guid WalletId = Guid.NewGuid();

    private readonly FakeWallet _wallet = new();
    private readonly FakeGame _game = new();
    private readonly RecordingBettingEvents _events = new();

    private BettingService CreateService(params IBetRule[] rules)
    {
        var bets = new InMemoryBetStore();
        var outbox = new BettingOutbox(bets, [_events], NullLogger<BettingOutbox>.Instance);

        return new BettingService(_wallet, _game, bets, outbox, rules, TimeProvider.System);
    }

    [Fact]
    public async Task ARuleThatRefuses_StopsTheBetBeforeAnyMoneyMoves()
    {
        var result = await CreateService(FakeRule.ThatRefuses("CoolingOff")).PlaceBetAsync(WalletId, 5m, Guid.NewGuid());

        Assert.False(result.IsPlaced);
        Assert.Equal(BetError.RuleViolation, result.Error);
        Assert.Equal(new BetRuleViolation("CoolingOff", "CoolingOff says no."), result.Violation);
        Assert.Empty(_wallet.Calls);
        Assert.Equal(0, _game.RoundsPlayed);
        Assert.Empty(_events.Events);
    }

    [Fact]
    public async Task ARule_IsToldWhoBetsAndHowMuch()
    {
        var rule = FakeRule.ThatAllows();

        await CreateService(rule).PlaceBetAsync(WalletId, 5m, Guid.NewGuid());

        var asked = Assert.Single(rule.Asked);
        Assert.Equal(WalletId, asked.WalletId);
        Assert.Equal(5m, asked.Stake);
    }

    [Fact]
    public async Task Rules_AreAskedInOrder_AndTheFirstRefusalDecides()
    {
        var first = FakeRule.ThatAllows();
        var second = FakeRule.ThatRefuses("StakeLimit");
        var third = FakeRule.ThatRefuses("CoolingOff");

        var result = await CreateService(first, second, third).PlaceBetAsync(WalletId, 5m, Guid.NewGuid());

        Assert.Equal("StakeLimit", result.Violation!.Rule);
        Assert.Single(first.Asked);
        Assert.Single(second.Asked);
        //nobody asks further once the answer is no
        Assert.Empty(third.Asked);
    }

    //a rule written by "a casino": nothing in betting had to change for it
    private sealed class NoBetsOverFive : IBetRule
    {
        public Task<BetRuleViolation?> CheckAsync(BetRequest bet, CancellationToken cancellationToken = default)
        {
            BetRuleViolation? violation = bet.Stake <= 5m
                ? null
                : new BetRuleViolation(nameof(NoBetsOverFive), "This casino takes bets up to 5.");

            return Task.FromResult(violation);
        }
    }
}
