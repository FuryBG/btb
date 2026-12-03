using Microsoft.Extensions.DependencyInjection;

namespace Betty.Messaging.Tests;

public class RegistrationTests
{
    private record OrderPlaced(int Id);

    private sealed class OrderCounter : IEventHandler<OrderPlaced>
    {
        public int Count { get; private set; }

        public Task HandleAsync(OrderPlaced @event, CancellationToken cancellationToken = default)
        {
            Count++;

            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task AddMessaging_AndAddEventHandler_ConnectAPublisherToASubscriber()
    {
        var services = new ServiceCollection();
        services.AddMessaging();
        services.AddEventHandler<OrderPlaced, OrderCounter>();

        await using var serviceProvider = services.BuildServiceProvider();
        await serviceProvider.GetRequiredService<IEventPublisher>().PublishAsync(new OrderPlaced(1));

        var counter = (OrderCounter)serviceProvider.GetRequiredService<IEventHandler<OrderPlaced>>();
        Assert.Equal(1, counter.Count);
    }
}
