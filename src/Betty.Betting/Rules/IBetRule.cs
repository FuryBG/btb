namespace Betty.Betting.Rules;

// Every registered rule is asked before any money moves. The first one that says no stops the bet.
public interface IBetRule
{
    // Returns null when the bet is allowed.
    Task<BetRuleViolation?> CheckAsync(BetRequest bet, CancellationToken cancellationToken = default);
}
