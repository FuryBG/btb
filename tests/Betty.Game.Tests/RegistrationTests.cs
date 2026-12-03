using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Betty.Game.Tests;

public class RegistrationTests
{
    private static readonly Dictionary<string, string?> ValidSettings = new()
    {
        ["SlotGame:MinBet"] = "0.5",
        ["SlotGame:MaxBet"] = "100",
        ["SlotGame:PayoutTiers:0:Name"] = "Always double",
        ["SlotGame:PayoutTiers:0:Chance"] = "1",
        ["SlotGame:PayoutTiers:0:MinMultiplier"] = "2",
        ["SlotGame:PayoutTiers:0:MaxMultiplier"] = "2"
    };

    private static ServiceCollection Register(Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();

        var services = new ServiceCollection();
        services.AddSlotGame(configuration);

        return services;
    }

    [Fact]
    public async Task AddSlotGame_IsEnoughToGetAWorkingGame()
    {
        //nothing else is registered: no wallet, no bus, no host
        await using var services = Register(ValidSettings).BuildServiceProvider();

        var game = services.GetRequiredService<IGame>();
        var result = await game.PlayAsync(5m);

        Assert.Equal(new BetLimits(0.5m, 100m), game.Limits);
        Assert.Equal(10m, result.Outcome!.WinAmount);
    }

    [Fact]
    public void InvalidConfiguration_IsRefusedWithEveryProblemListed()
    {
        using var services = Register(new Dictionary<string, string?>
        {
            ["SlotGame:MinBet"] = "0"
        }).BuildServiceProvider();

        var ex = Assert.Throws<OptionsValidationException>(() => services.GetRequiredService<IGame>());

        Assert.Contains("MinBet must be positive.", ex.Failures);
        Assert.Contains("At least one payout tier is required.", ex.Failures);
    }
}
