using Betty.Game.Configuration;
using Microsoft.Extensions.Options;

namespace Betty.Game.Internal;

internal sealed class SlotGameOptionsValidator : IValidateOptions<SlotGameOptions>
{
    public ValidateOptionsResult Validate(string? name, SlotGameOptions options)
    {
        var errors = FindErrors(options);

        if (errors.Count == 0)
        {
            return ValidateOptionsResult.Success;
        }

        return ValidateOptionsResult.Fail(errors);
    }

    public static IReadOnlyList<string> FindErrors(SlotGameOptions options)
    {
        var errors = new List<string>();

        if (options.MinBet <= 0)
        {
            errors.Add("MinBet must be positive.");
        }

        if (options.MaxBet < options.MinBet)
        {
            errors.Add("MaxBet must be greater than or equal to MinBet.");
        }

        if (options.DecimalPlaces < 0 || options.DecimalPlaces > 8)
        {
            errors.Add("DecimalPlaces must be between 0 and 8.");
        }

        if (options.PayoutTiers.Count == 0)
        {
            errors.Add("At least one payout tier is required.");
            return errors;
        }

        for (var i = 0; i < options.PayoutTiers.Count; i++)
        {
            AddTierErrors(options.PayoutTiers[i], position: i + 1, errors);
        }

        if (options.PayoutTiers.Sum(tier => tier.Chance) != 1m)
        {
            errors.Add("The chances of all payout tiers must add up to 1.");
        }

        return errors;
    }

    private static void AddTierErrors(PayoutTier tier, int position, List<string> errors)
    {
        var name = $"Payout tier '{tier.Name}'";
        if (string.IsNullOrWhiteSpace(tier.Name))
        {
            name = $"Payout tier #{position}";
        }

        if (tier.Chance <= 0 || tier.Chance > 1)
        {
            errors.Add($"{name}: Chance must be greater than 0 and at most 1.");
        }

        if (tier.MinMultiplier < 0)
        {
            errors.Add($"{name}: MinMultiplier cannot be negative.");
        }

        if (tier.MaxMultiplier < tier.MinMultiplier)
        {
            errors.Add($"{name}: MaxMultiplier must be greater than or equal to MinMultiplier.");
        }
    }
}
