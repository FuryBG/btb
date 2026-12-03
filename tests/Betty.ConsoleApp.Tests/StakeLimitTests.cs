using Betty.Betting.Rules;
using Betty.ConsoleApp.Rules;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Betty.ConsoleApp.Tests;

public class StakeLimitTests
{
    private static BetRequest Bet(decimal stake)
    {
        return new BetRequest(Guid.NewGuid(), stake, DateTimeOffset.UtcNow);
    }

    private static Task<BetRuleViolation?> CheckAsync(decimal stake, decimal maxStake = 5m)
    {
        var rule = new StakeLimitRule(Options.Create(new StakeLimitOptions { MaxStake = maxStake }));

        return rule.CheckAsync(Bet(stake));
    }

    [Theory]
    [InlineData(0.01)]
    [InlineData(4.99)]
    [InlineData(5)]
    public async Task AStakeUpToTheLimit_IsAllowed(decimal stake)
    {
        Assert.Null(await CheckAsync(stake));
    }

    [Theory]
    [InlineData(5.01)]
    [InlineData(100)]
    public async Task AStakeOverTheLimit_IsRefused(decimal stake)
    {
        var violation = await CheckAsync(stake);

        Assert.Equal(new BetRuleViolation("StakeLimit", "Stake limit: one bet can be at most 5.00."), violation);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData(null)]
    public void AnInvalidOrMissingLimit_IsRefusedAtStartup(string? maxStake)
    {
        using var services = Register(maxStake).BuildServiceProvider();

        var ex = Assert.Throws<OptionsValidationException>(() => services.GetServices<IBetRule>());

        Assert.Equal(["StakeLimit: MaxStake must be positive."], ex.Failures);
    }

    private static ServiceCollection Register(string? maxStake)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Betting:StakeLimit:MaxStake"] = maxStake })
            .Build();

        var services = new ServiceCollection();
        services.AddStakeLimit(configuration);

        return services;
    }
}
