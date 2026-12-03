using Betty.Betting;
using Betty.Game;
using Betty.Wallet;

namespace Betty.ConsoleApp.Commands;

internal sealed class BetCommand : ICommand
{
    private readonly IBettingService _betting;
    private readonly IGame _game;
    private readonly IWalletService _wallets;
    private readonly PlayerSession _player;

    public BetCommand(IBettingService betting, IGame game, IWalletService wallets, PlayerSession player)
    {
        _betting = betting;
        _game = game;
        _wallets = wallets;
        _player = player;
    }

    public string Name
    {
        get { return "bet"; }
    }

    public string Usage
    {
        get { return "bet <amount>"; }
    }

    public async Task<string?> ExecuteAsync(string[] arguments, CancellationToken cancellationToken = default)
    {
        if (arguments.Length != 1 || !MoneyText.TryParse(arguments[0], out var amount))
        {
            return null;
        }

        // a new request id for every typed command (see DepositCommand)
        var requestId = Guid.CreateVersion7();

        var result = await _betting.PlaceBetAsync(_player.WalletId, amount, requestId, cancellationToken);
        var answer = ToMessage(result);

        var balance = await _wallets.GetBalanceAsync(_player.WalletId, cancellationToken);

        return Messages.WithBalance(answer, balance);
    }

    private string ToMessage(BetResult result)
    {
        if (result.IsWin)
        {
            return $"Congrats - you won {MoneyText.Format(result.WinAmount)}!";
        }

        if (result.IsPlaced)
        {
            return "No luck this time!";
        }

        if (result.Violation is not null)
        {
            return result.Violation.Message;
        }

        if (result.Error == BetError.StakeOutOfRange)
        {
            var limits = _game.Limits;

            return $"Bet must be between {MoneyText.Format(limits.MinStake)} and {MoneyText.Format(limits.MaxStake)}.";
        }

        if (result.Error == BetError.InvalidStake)
        {
            return Messages.TooManyDecimalPlaces;
        }

        if (result.Error == BetError.InsufficientFunds)
        {
            return Messages.InsufficientFunds;
        }

        if (result.Error == BetError.AlreadyPlaced)
        {
            return "This bet was already placed.";
        }

        return "The bet could not be placed.";
    }
}
