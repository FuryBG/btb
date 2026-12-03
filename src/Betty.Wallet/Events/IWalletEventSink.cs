namespace Betty.Wallet.Events;

public interface IWalletEventSink
{
    Task PublishAsync(FundsCredited @event, CancellationToken cancellationToken = default);

    Task PublishAsync(FundsDebited @event, CancellationToken cancellationToken = default);
}
