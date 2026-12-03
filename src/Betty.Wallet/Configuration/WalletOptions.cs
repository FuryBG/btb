namespace Betty.Wallet.Configuration;

public sealed class WalletOptions
{
    public const string SectionName = "Wallet";

    // The biggest amount one deposit, withdrawal or debit can move. Money owed to the player is not held to it.
    public decimal MaxAmount { get; init; }

    // Deposits stop here. Money owed to the player is still accepted above it.
    public decimal MaxBalance { get; init; }

    // Digits after the decimal point: 2 for money with cents, 0 for whole tokens or coins.
    public int DecimalPlaces { get; init; } = 2;

    public TimeSpan OutboxRetryInterval { get; init; } = TimeSpan.FromSeconds(5);
}
