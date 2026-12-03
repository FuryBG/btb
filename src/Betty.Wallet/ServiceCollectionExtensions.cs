using Betty.Wallet.Configuration;
using Betty.Wallet.Events;
using Betty.Wallet.Internal;
using Betty.Wallet.Ledger;
using Betty.Wallet.Rules;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Betty.Wallet;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddWallet(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddLogging();

        services.AddOptions<WalletOptions>()
            .Bind(configuration.GetSection(WalletOptions.SectionName))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<WalletOptions>, WalletOptionsValidator>();

        services.AddSingleton<ILedgerStore, InMemoryLedgerStore>();
        services.TryAddSingleton(TimeProvider.System);

        services.AddSingleton<WalletOutbox>();
        services.AddSingleton<IWalletOutbox>(serviceProvider => serviceProvider.GetRequiredService<WalletOutbox>());
        // one wallet service behind both interfaces: it holds the locks of the wallets
        services.AddSingleton<WalletService>();
        services.AddSingleton<IWalletService>(serviceProvider => serviceProvider.GetRequiredService<WalletService>());
        services.AddSingleton<IWalletTransactions>(serviceProvider => serviceProvider.GetRequiredService<WalletService>());
        services.AddSingleton<ILedger>(serviceProvider => serviceProvider.GetRequiredService<ILedgerStore>());

        // always on: sends the events that could not be sent the first time
        services.AddHostedService<WalletOutboxRetry>();

        return services;
    }

    // A casino's own rule for deposits and withdrawals. Rules are asked in the order they were added.
    public static IServiceCollection AddWalletRule<TRule>(this IServiceCollection services)
        where TRule : class, IWalletRule
    {
        services.AddSingleton<IWalletRule, TRule>();

        return services;
    }
}
