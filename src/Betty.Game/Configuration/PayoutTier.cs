namespace Betty.Game.Configuration;

public sealed record PayoutTier
{
    public string Name { get; init; } = "";

    // Share of the spins that land in this tier, from 0 to 1.
    public decimal Chance { get; init; }

    public decimal MinMultiplier { get; init; }

    public decimal MaxMultiplier { get; init; }

    public bool IsLosing
    {
        get { return MaxMultiplier == 0; }
    }
}
