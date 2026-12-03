using Betty.Wallet.Configuration;
using Betty.Wallet.Internal;

namespace Betty.Wallet.Tests;

public class WalletOptionsValidatorTests
{
    private static IReadOnlyList<string> FindErrors(decimal maxAmount, decimal maxBalance)
    {
        return WalletOptionsValidator.FindErrors(new WalletOptions { MaxAmount = maxAmount, MaxBalance = maxBalance });
    }

    [Fact]
    public void SensibleLimits_AreValid()
    {
        Assert.Empty(FindErrors(maxAmount: 1000m, maxBalance: 5000m));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void MaxAmount_MustBePositive(decimal maxAmount)
    {
        Assert.Equal(["MaxAmount must be positive."], FindErrors(maxAmount, maxBalance: 1000m));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(9)]
    public void DecimalPlaces_MustBeBetweenZeroAndEight(int decimalPlaces)
    {
        var options = new WalletOptions { MaxAmount = 100m, MaxBalance = 100m, DecimalPlaces = decimalPlaces };

        var errors = WalletOptionsValidator.FindErrors(options);

        Assert.Equal(["DecimalPlaces must be between 0 and 8."], errors);
    }

    [Fact]
    public void Limits_CannotBeAboveTheCeiling()
    {
        var aboveTheCeiling = WalletOptionsValidator.Ceiling + 1m;

        var errors = FindErrors(aboveTheCeiling, aboveTheCeiling);

        Assert.Equal(
            [
                "MaxAmount cannot be more than 1000000000000000.",
                "MaxBalance cannot be more than 1000000000000000."
            ],
            errors);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void TheOutboxRetryInterval_MustBeLongerThanZero(int seconds)
    {
        var options = new WalletOptions { MaxAmount = 1000m, MaxBalance = 1000m, OutboxRetryInterval = TimeSpan.FromSeconds(seconds) };

        Assert.Equal(["OutboxRetryInterval must be longer than zero."], WalletOptionsValidator.FindErrors(options));
    }
}
