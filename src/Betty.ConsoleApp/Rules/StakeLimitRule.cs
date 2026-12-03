using System.Globalization;
using Betty.Betting.Rules;
using Microsoft.Extensions.Options;

namespace Betty.ConsoleApp.Rules;

internal sealed class StakeLimitRule : IBetRule
{
    public const string RuleName = "StakeLimit";

    private readonly decimal _maxStake;

    public StakeLimitRule(IOptions<StakeLimitOptions> options)
    {
        _maxStake = options.Value.MaxStake;
    }

    public Task<BetRuleViolation?> CheckAsync(BetRequest bet, CancellationToken cancellationToken = default)
    {
        BetRuleViolation? violation = null;

        if (bet.Stake > _maxStake)
        {
            var limit = _maxStake.ToString("0.00", CultureInfo.InvariantCulture);

            violation = new BetRuleViolation(RuleName, $"Stake limit: one bet can be at most {limit}.");
        }

        // this rule only looks at the bet itself, so it has nothing to wait for
        return Task.FromResult(violation);
    }
}
