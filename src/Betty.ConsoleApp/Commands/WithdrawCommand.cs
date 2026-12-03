using Betty.Wallet;

namespace Betty.ConsoleApp.Commands;

internal sealed class WithdrawCommand : ICommand
{
    private readonly IWalletService _wallets;
    private readonly PlayerSession _player;

    public WithdrawCommand(IWalletService wallets, PlayerSession player)
    {
        _wallets = wallets;
        _player = player;
    }

    public string Name
    {
        get { return "withdraw"; }
    }

    public string Usage
    {
        get { return "withdraw <amount>"; }
    }

    public async Task<string?> ExecuteAsync(string[] arguments, CancellationToken cancellationToken = default)
    {
        if (arguments.Length != 1 || !MoneyText.TryParse(arguments[0], out var amount))
        {
            return null;
        }

        // a new request id for every typed command (see DepositCommand)
        var requestId = Guid.CreateVersion7();

        var result = await _wallets.WithdrawAsync(_player.WalletId, amount, requestId, cancellationToken);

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

        return $"Your withdrawal of {MoneyText.Format(amount)} was successful.";
    }
}
