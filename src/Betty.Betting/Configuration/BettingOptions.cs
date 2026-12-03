namespace Betty.Betting.Configuration;

public sealed class BettingOptions
{
    public const string SectionName = "Betting";

    // how often betting sends the events it still owes
    public TimeSpan OutboxRetryInterval { get; init; } = TimeSpan.FromSeconds(5);
}
