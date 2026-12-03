using Betty.Wallet.Rules;

namespace Betty.Wallet;

public sealed record WalletResult
{
    private WalletResult(WalletError? error, bool isRepeat, WalletRuleViolation? violation)
    {
        Error = error;
        IsRepeat = isRepeat;
        Violation = violation;
    }

    public WalletError? Error { get; }

    // set when a wallet rule refused the movement
    public WalletRuleViolation? Violation { get; }

    // true when this request was already done by an earlier call: it is a success, and no money moved this time
    public bool IsRepeat { get; }

    public bool IsSuccess
    {
        get { return Error is null; }
    }

    public static WalletResult Success()
    {
        return new WalletResult(error: null, isRepeat: false, violation: null);
    }

    public static WalletResult Repeat()
    {
        return new WalletResult(error: null, isRepeat: true, violation: null);
    }

    public static WalletResult Failure(WalletError error)
    {
        return new WalletResult(error, isRepeat: false, violation: null);
    }

    public static WalletResult RejectedByRule(WalletRuleViolation violation)
    {
        return new WalletResult(WalletError.RuleViolation, isRepeat: false, violation);
    }
}
