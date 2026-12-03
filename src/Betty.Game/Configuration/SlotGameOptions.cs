namespace Betty.Game.Configuration;

public sealed class SlotGameOptions
{
    public const string SectionName = "SlotGame";

    public decimal MinBet { get; init; }

    public decimal MaxBet { get; init; }

    // Digits after the decimal point: 2 for cents, 0 for whole tokens. It must match the wallet's, or the wallet refuses the win.
    public int DecimalPlaces { get; init; } = 2;

    // Every spin lands in exactly one tier, so the chances must add up to 1.
    public IReadOnlyList<PayoutTier> PayoutTiers { get; init; } = [];
}
