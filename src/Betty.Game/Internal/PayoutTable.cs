using Betty.Game.Configuration;

namespace Betty.Game.Internal;

internal sealed class PayoutTable
{
    private readonly IReadOnlyList<PayoutTier> _tiers;

    public PayoutTable(IReadOnlyList<PayoutTier> tiers)
    {
        _tiers = tiers;
    }

    // Lays the tiers next to each other on a 0..1 line and sees where the roll lands.
    public PayoutTier PickTier(double roll)
    {
        var position = (decimal)roll;
        var upperBound = 0m;

        foreach (var tier in _tiers)
        {
            upperBound += tier.Chance;

            if (position < upperBound)
            {
                return tier;
            }
        }

        // not reachable with valid options: the chances add up to 1 and the roll is below 1
        return _tiers[^1];
    }
}
