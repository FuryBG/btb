using Microsoft.Extensions.DependencyInjection;

namespace Betty.Messaging.Tests;

//the inbox: a message that arrives twice is handled once
public class InboxTests
{
    private record PaymentReceived(decimal Amount);

    //adds up what it was told about
    private sealed class Total : IEventHandler<PaymentReceived>
    {
        public decimal Sum { get; private set; }

        public Task HandleAsync(PaymentReceived @event, CancellationToken cancellationToken = default)
        {
            Sum += @event.Amount;

            return Task.CompletedTask;
        }
    }

    //fails as long as it is told to, then works; counts what it handled
    private sealed class FlakyCounter : IEventHandler<PaymentReceived>
    {
        public bool IsBroken { get; set; }

        public int Handled { get; private set; }

        public Task HandleAsync(PaymentReceived @event, CancellationToken cancellationToken = default)
        {
            if (IsBroken)
            {
                throw new InvalidOperationException("This handler is down.");
            }

            Handled++;

            return Task.CompletedTask;
        }
    }

    private static ServiceProvider Build(params IEventHandler<PaymentReceived>[] handlers)
    {
        var services = new ServiceCollection();
        services.AddMessaging();

        foreach (var handler in handlers)
        {
            services.AddSingleton(handler);
        }

        return services.BuildServiceProvider();
    }

    [Fact]
    public async Task TheSameMessageTwice_IsHandledOnce()
    {
        var total = new Total();
        await using var services = Build(total);
        var publisher = services.GetRequiredService<IEventPublisher>();
        var messageId = Guid.NewGuid();

        await publisher.PublishAsync(new PaymentReceived(10m), messageId);
        await publisher.PublishAsync(new PaymentReceived(10m), messageId);

        Assert.Equal(10m, total.Sum);
    }

    [Fact]
    public async Task AMessageWithoutAnId_IsAlwaysNew()
    {
        var total = new Total();
        await using var services = Build(total);
        var publisher = services.GetRequiredService<IEventPublisher>();

        await publisher.PublishAsync(new PaymentReceived(10m));
        await publisher.PublishAsync(new PaymentReceived(10m));

        Assert.Equal(20m, total.Sum);
    }

    [Fact]
    public async Task WhenOneHandlerFailed_PublishingAgainReachesOnlyThatOne()
    {
        //this is how the outbox and the inbox work together: the publisher retries the whole message,
        //and the handlers that already did their work are not asked to do it again
        var total = new Total();
        var flaky = new FlakyCounter { IsBroken = true };
        await using var services = Build(total, flaky);
        var publisher = services.GetRequiredService<IEventPublisher>();
        var messageId = Guid.NewGuid();

        await Assert.ThrowsAsync<AggregateException>(() => publisher.PublishAsync(new PaymentReceived(10m), messageId));

        Assert.Equal(10m, total.Sum);
        Assert.Equal(0, flaky.Handled);

        flaky.IsBroken = false;
        await publisher.PublishAsync(new PaymentReceived(10m), messageId);

        Assert.Equal(10m, total.Sum);
        Assert.Equal(1, flaky.Handled);
    }
}
