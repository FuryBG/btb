using System.Globalization;
using Betty.Wallet.Ledger;

namespace Betty.ConsoleApp.Commands;

internal sealed class HistoryCommand : ICommand
{
    private readonly ILedger _ledger;
    private readonly PlayerSession _player;
    private readonly TimeProvider _timeProvider;

    public HistoryCommand(ILedger ledger, PlayerSession player, TimeProvider timeProvider)
    {
        _ledger = ledger;
        _player = player;
        _timeProvider = timeProvider;
    }

    public string Name
    {
        get { return "history"; }
    }

    public string Usage
    {
        get { return Name; }
    }

    public async Task<string?> ExecuteAsync(string[] arguments, CancellationToken cancellationToken = default)
    {
        if (arguments.Length != 0)
        {
            return null;
        }

        var entries = await _ledger.GetEntriesAsync(_player.WalletId, cancellationToken);

        var lines = entries
            .Select((entry, index) => $"{index + 1}. {Describe(entry)}")
            .ToList();

        if (lines.Count == 0)
        {
            return "No transactions yet.";
        }

        return string.Join(Environment.NewLine, lines);
    }

    private string Describe(LedgerEntry entry)
    {
        // the ledger keeps the time in UTC, the player sees local time
        var localTime = TimeZoneInfo.ConvertTime(entry.Timestamp, _timeProvider.LocalTimeZone);
        var time = localTime.ToString("HH:mm:ss", CultureInfo.InvariantCulture);

        return $"{time} {entry.Reason} {MoneyText.Format(entry.Amount)} -> balance {MoneyText.Format(entry.BalanceAfter)}";
    }
}
