using Betty.Wallet;

namespace Betty.ConsoleApp.Commands;

internal sealed class DepositCommand : ICommand
{
    private readonly IWalletService _wallets;
    private readonly PlayerSession _player;

    public DepositCommand(IWalletService wallets, PlayerSession player)
    {
        _wallets = wallets;
        _player = player;
    }

    public string Name
    {
        get { return "deposit"; }
    }

    public string Usage
    {
        get { return "deposit <amount>"; }
    }

    public async Task<string?> ExecuteAsync(string[] arguments, CancellationToken cancellationToken = default)
    {
        if (arguments.Length != 1 || !MoneyText.TryParse(arguments[0], out var amount))
        {
            return null;
        }

        // A new request id for every typed command. A client over a network would create it and send the same one again on a retry.
        var requestId = Guid.CreateVersion7();

        var result = await _wallets.DepositAsync(_player.WalletId, amount, requestId, cancellationToken);

        var answer = ToMessage(result, amount);

        var balance = await _wallets.GetBalanceAsync(_player.WalletId, cancellationToken);

        return Messages.WithBalance(answer, balance);
    }

    private static string ToMessage(WalletResult result, decimal amount)
    {
        if (result.Violation is not null)
        {
            return result.Violation.Message;
        }

        if (result.Error is not null)
        {
            return Messages.Describe(result.Error.Value);
        }

        return $"Your deposit of {MoneyText.Format(amount)} was successful.";
    }
}
