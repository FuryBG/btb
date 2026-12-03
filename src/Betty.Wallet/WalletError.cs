namespace Betty.Wallet;

public enum WalletError
{
    NonPositiveAmount,
    TooManyDecimalPlaces,
    AmountTooLarge,
    InsufficientFunds,

    // a deposit would push the balance over the limit
    BalanceLimitExceeded,

    // one of the casino's wallet rules did not allow it; WalletResult.Violation says which and why
    RuleViolation,

    // the request id was already used for a different movement
    RequestConflict
}
