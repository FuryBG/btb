namespace Betty.ConsoleApp.Rules;

internal sealed class DailyDepositLimitOptions
{
    public const string SectionName = "Wallet:DailyDepositLimit";

    public decimal MaxDeposit { get; init; }
}
