using Betty.Game.Configuration;
using Betty.Game.Internal;
using Betty.Game.Tests.Helpers;

namespace Betty.Game.Tests;

public class SlotGameOptionsValidatorTests
{
    private static PayoutTier Tier(decimal chance, decimal min = 0m, decimal max = 0m, string name = "")
    {
        return new PayoutTier { Name = name, Chance = chance, MinMultiplier = min, MaxMultiplier = max };
    }

    private static IReadOnlyList<string> FindErrors(SlotGameOptions options)
    {
        return SlotGameOptionsValidator.FindErrors(options);
    }

    [Fact]
    public void StandardOptions_AreValid()
    {
        Assert.Empty(FindErrors(TestOptions.Create()));
    }

    [Fact]
    public void MinBet_MustBePositive()
    {
        var errors = FindErrors(TestOptions.Create(minBet: 0m));

        Assert.Equal(["MinBet must be positive."], errors);
    }

    [Fact]
    public void MaxBet_CannotBeBelowMinBet()
    {
        var errors = FindErrors(TestOptions.Create(minBet: 10m, maxBet: 5m));

        Assert.Equal(["MaxBet must be greater than or equal to MinBet."], errors);
    }

    [Fact]
    public void PayoutTiers_AreRequired()
    {
        var errors = FindErrors(TestOptions.Create(tiers: []));

        Assert.Equal(["At least one payout tier is required."], errors);
    }

    [Theory]
    [InlineData(0.6, 0.5)]  //more than 100%
    [InlineData(0.5, 0.4)]  //less than 100%
    public void Chances_MustAddUpToOne(decimal first, decimal second)
    {
        var errors = FindErrors(TestOptions.Create(tiers: [Tier(first), Tier(second, max: 2m)]));

        Assert.Equal(["The chances of all payout tiers must add up to 1."], errors);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-0.1)]
    [InlineData(1.1)]
    public void Chance_MustBeAboveZeroAndAtMostOne(decimal chance)
    {
        var errors = FindErrors(TestOptions.Create(tiers: [Tier(chance, name: "Broken"), Tier(1m)]));

        Assert.Contains("Payout tier 'Broken': Chance must be greater than 0 and at most 1.", errors);
    }

    [Fact]
    public void MinMultiplier_CannotBeNegative()
    {
        var errors = FindErrors(TestOptions.Create(tiers: [Tier(1m, min: -1m, max: 2m, name: "Broken")]));

        Assert.Equal(["Payout tier 'Broken': MinMultiplier cannot be negative."], errors);
    }

    [Fact]
    public void MaxMultiplier_CannotBeBelowMinMultiplier()
    {
        //a tier without a name is reported by its position
        var errors = FindErrors(TestOptions.Create(tiers: [Tier(0.5m), Tier(0.5m, min: 5m, max: 2m)]));

        Assert.Equal(["Payout tier #2: MaxMultiplier must be greater than or equal to MinMultiplier."], errors);
    }

    [Fact]
    public void AllProblems_AreReportedTogether()
    {
        var errors = FindErrors(TestOptions.Create(minBet: 0m, maxBet: -1m, tiers: [Tier(0.5m)]));

        Assert.Equal(3, errors.Count);
    }
}
