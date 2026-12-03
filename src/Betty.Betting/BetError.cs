namespace Betty.Betting;

public enum BetError
{
    StakeOutOfRange,
    InvalidStake,
    InsufficientFunds,
    StakeRefused,

    // a bet with this request id was already placed and has no result to give (it is still open, or it was refunded)
    AlreadyPlaced,

    // one of the casino's bet rules did not allow it; BetResult.Violation says which and why
    RuleViolation
}
