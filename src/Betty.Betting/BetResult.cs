using Betty.Betting.Rules;

namespace Betty.Betting;

public sealed record BetResult
{
    private BetResult(Guid? betId, decimal winAmount, BetError? error, BetRuleViolation? violation)
    {
        BetId = betId;
        WinAmount = winAmount;
        Error = error;
        Violation = violation;
    }

    public Guid? BetId { get; }

    public decimal WinAmount { get; }

    public BetError? Error { get; }

    public BetRuleViolation? Violation { get; }

    public bool IsPlaced
    {
        get { return Error is null; }
    }

    public bool IsWin
    {
        get { return WinAmount > 0; }
    }

    public static BetResult Placed(Guid betId, decimal winAmount)
    {
        return new BetResult(betId, winAmount, null, null);
    }

    public static BetResult Rejected(BetError error)
    {
        return new BetResult(null, 0m, error, null);
    }

    public static BetResult RejectedByRule(BetRuleViolation violation)
    {
        return new BetResult(null, 0m, BetError.RuleViolation, violation);
    }
}
