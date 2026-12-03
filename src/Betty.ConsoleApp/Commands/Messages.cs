using Betty.Wallet;

namespace Betty.ConsoleApp.Commands;

internal static class Messages
{
    public const string TooManyDecimalPlaces = "Amount can have maximum two decimal places.";
    public const string InsufficientFunds = "Insufficient funds.";

    public static string WithBalance(string answer, decimal balance)
    {
        return $"{answer} Your current balance is: {MoneyText.Format(balance)}";
    }

    public static string Describe(WalletError error)
    {
        return error switch
        {
            WalletError.NonPositiveAmount => "Amount must be a positive number.",
            WalletError.TooManyDecimalPlaces => TooManyDecimalPlaces,
            WalletError.AmountTooLarge => "Amount is too large.",
            WalletError.InsufficientFunds => InsufficientFunds,
            WalletError.BalanceLimitExceeded => "The wallet cannot hold that much.",
            _ => "The operation could not be completed."
        };
    }
}
