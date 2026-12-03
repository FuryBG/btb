using Betty.Betting.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Betty.Betting.Internal;

internal sealed class BettingOutboxRetry : BackgroundService
{
    private readonly BettingOutbox _outbox;
    private readonly TimeSpan _interval;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<BettingOutboxRetry> _logger;

    public BettingOutboxRetry(BettingOutbox outbox, IOptions<BettingOptions> options, TimeProvider timeProvider, ILogger<BettingOutboxRetry> logger)
    {
        _outbox = outbox;
        _interval = options.Value.OutboxRetryInterval;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(_interval, _timeProvider);

        try
        {
            // the first round runs at once: it picks up what an earlier run left behind
            do
            {
                try
                {
                    var announced = await _outbox.AnnouncePendingAsync(stoppingToken);

                    if (announced > 0)
                    {
                        _logger.LogInformation("Announced {Count} betting event(s) that were still owed.", announced);
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // an exception that escapes a background service stops the whole host, so it is logged and tried again
                    _logger.LogError(ex, "The outbox could not be read. It is tried again on the next round.");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
        {
            // the host is stopping
        }
    }
}
