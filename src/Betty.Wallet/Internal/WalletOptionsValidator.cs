using Betty.Wallet.Configuration;
using Microsoft.Extensions.Options;

namespace Betty.Wallet.Internal;

internal sealed class WalletOptionsValidator : IValidateOptions<WalletOptions>
{
    // No limit may be above this, so the balance stays far away from overflow.
    public const decimal Ceiling = 1_000_000_000_000_000m;

    public const int MaxDecimalPlaces = 8;

    public ValidateOptionsResult Validate(string? name, WalletOptions options)
    {
        var errors = FindErrors(options);

        if (errors.Count == 0)
        {
            return ValidateOptionsResult.Success;
        }

        return ValidateOptionsResult.Fail(errors);
    }

    public static IReadOnlyList<string> FindErrors(WalletOptions options)
    {
        var errors = new List<string>();

        AddLimitErrors(nameof(WalletOptions.MaxAmount), options.MaxAmount, errors);
        AddLimitErrors(nameof(WalletOptions.MaxBalance), options.MaxBalance, errors);

        if (options.DecimalPlaces < 0 || options.DecimalPlaces > MaxDecimalPlaces)
        {
            errors.Add($"DecimalPlaces must be between 0 and {MaxDecimalPlaces}.");
        }

        if (options.OutboxRetryInterval <= TimeSpan.Zero)
        {
            errors.Add("OutboxRetryInterval must be longer than zero.");
        }

        return errors;
    }

    private static void AddLimitErrors(string name, decimal limit, List<string> errors)
    {
        if (limit <= 0)
        {
            errors.Add($"{name} must be positive.");
        }

        if (limit > Ceiling)
        {
            errors.Add($"{name} cannot be more than {Ceiling:0}.");
        }
    }
}
