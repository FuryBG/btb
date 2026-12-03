using Microsoft.Extensions.Configuration;

namespace Betty.ConsoleApp.Tests.Helpers;

//configuration for tests that do not read the real appsettings.json
internal static class TestConfiguration
{
    //valid wallet limits and bet rules nobody runs into, plus whatever the test adds or changes
    public static IConfiguration Create(Dictionary<string, string?>? extraSettings = null)
    {
        var settings = new Dictionary<string, string?>
        {
            ["Wallet:MaxAmount"] = "1000000000000",
            ["Wallet:MaxBalance"] = "1000000000000",
            ["Betting:StakeLimit:MaxStake"] = "1000000",
            ["Wallet:DailyDepositLimit:MaxDeposit"] = "1000000000000"
        };

        if (extraSettings is not null)
        {
            foreach (var setting in extraSettings)
            {
                settings[setting.Key] = setting.Value;
            }
        }

        return new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
    }
}
