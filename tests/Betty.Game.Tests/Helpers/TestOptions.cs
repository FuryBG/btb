using Betty.Game.Configuration;
using Betty.Game.Internal;
using Microsoft.Extensions.Options;

namespace Betty.Game.Tests.Helpers;

internal static class TestOptions
{
    //the rules from the task: 50% lose, 40% win up to x2, 10% win between x2 and x10
    public static PayoutTier[] StandardTiers
    {
        get
        {
            return
            [
                new PayoutTier { Name = "Lose", Chance = 0.5m, MinMultiplier = 0m, MaxMultiplier = 0m },
                new PayoutTier { Name = "Small win", Chance = 0.4m, MinMultiplier = 0m, MaxMultiplier = 2m },
                new PayoutTier { Name = "Big win", Chance = 0.1m, MinMultiplier = 2m, MaxMultiplier = 10m }
            ];
        }
    }

    public static SlotGameOptions Create(decimal minBet = 1m, decimal maxBet = 10m, PayoutTier[]? tiers = null)
    {
        return new SlotGameOptions
        {
            MinBet = minBet,
            MaxBet = maxBet,
            PayoutTiers = tiers ?? StandardTiers
        };
    }

    public static SlotGame CreateGame(IRandomSource random, SlotGameOptions? options = null)
    {
        return new SlotGame(Options.Create(options ?? Create()), random);
    }
}
