using Betty.Game.Configuration;
using Microsoft.Extensions.Options;

namespace Betty.Game.Internal;

internal sealed class SlotGame : IGame
{
    private readonly int _decimalPlaces;
    private readonly decimal _smallestWin;

    private readonly PayoutTable _payoutTable;
    private readonly IRandomSource _random;

    public SlotGame(IOptions<SlotGameOptions> options, IRandomSource random)
    {
        var rules = options.Value;

        Limits = new BetLimits(rules.MinBet, rules.MaxBet);
        _decimalPlaces = rules.DecimalPlaces;
        _smallestWin = SmallestAmount(rules.DecimalPlaces);
        _payoutTable = new PayoutTable(rules.PayoutTiers);
        _random = random;
    }

    public BetLimits Limits { get; }

    public PlayRejection? CheckStake(decimal stake)
    {
        if (stake < Limits.MinStake || stake > Limits.MaxStake)
        {
            return PlayRejection.StakeOutOfRange;
        }

        if (decimal.Round(stake, _decimalPlaces) != stake)
        {
            return PlayRejection.TooManyDecimalPlaces;
        }

        return null;
    }

    public Task<PlayResult> PlayAsync(decimal stake, CancellationToken cancellationToken = default)
    {
        var rejection = CheckStake(stake);
        if (rejection is not null)
        {
            return Task.FromResult(PlayResult.Rejected(rejection.Value));
        }

        // the last moment the round can still be called off
        cancellationToken.ThrowIfCancellationRequested();

        var tier = _payoutTable.PickTier(_random.NextDouble());
        var winAmount = CalculateWin(stake, tier);

        // this game answers at once; the method is async because another game could be a remote service
        return Task.FromResult(PlayResult.Played(new GameOutcome(stake, winAmount)));
    }

    private decimal CalculateWin(decimal stake, PayoutTier tier)
    {
        if (tier.IsLosing)
        {
            return 0m;
        }

        var multiplier = tier.MinMultiplier;
        var range = tier.MaxMultiplier - tier.MinMultiplier;

        if (range > 0)
        {
            var percent = (decimal)_random.NextDouble();
            multiplier += percent * range;
        }

        var win = Math.Round(stake * multiplier, _decimalPlaces, MidpointRounding.AwayFromZero);

        // a winning tier always pays something, even when the multiplier is close to 0
        return Math.Max(win, _smallestWin);
    }

    // one cent for 2 decimal places, one whole token for 0
    private static decimal SmallestAmount(int decimalPlaces)
    {
        var amount = 1m;

        for (var i = 0; i < decimalPlaces; i++)
        {
            amount /= 10m;
        }

        return amount;
    }
}
