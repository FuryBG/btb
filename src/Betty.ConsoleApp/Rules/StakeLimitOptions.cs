namespace Betty.ConsoleApp.Rules;

internal sealed class StakeLimitOptions
{
    public const string SectionName = "Betting:StakeLimit";

    public decimal MaxStake { get; init; }
}
