using Betty.Messaging.Internal;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Betty.Messaging.Tests;

public class InMemoryEventBusTests
{
    private record OrderPlaced(int Id);

    private record OrderCancelled(int Id);

    //remembers every event it was given
    private sealed class Collector<TEvent> : IEventHandler<TEvent>
    {
        public List<TEvent> Received { get; } = new();

        public Task HandleAsync(TEvent @event, CancellationToken cancellationToken = default)
        {
            Received.Add(@event);

            return Task.CompletedTask;
        }
    }

    private sealed class BrokenHandler : IEventHandler<OrderPlaced>
    {
        public Task HandleAsync(OrderPlaced @event, CancellationToken cancellationToken = default)
        {
            throw new InvalidOperationException("This subscriber is broken.");
        }
    }

    private static InMemoryEventBus CreateBus(Action<ServiceCollection> register)
    {
        var services = new ServiceCollection();
        register(services);

        var scopeFactory = services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>();

        return new InMemoryEventBus(scopeFactory, new InMemoryInbox(), NullLogger<InMemoryEventBus>.Instance);
    }

    [Fact]
    public async Task Publish_DeliversTheEventToEveryHandler()
    {
        var first = new Collector<OrderPlaced>();
        var second = new Collector<OrderPlaced>();
        var bus = CreateBus(services =>
        {
            services.AddSingleton<IEventHandler<OrderPlaced>>(first);
            services.AddSingleton<IEventHandler<OrderPlaced>>(second);
        });

        await bus.PublishAsync(new OrderPlaced(1));

        Assert.Single(first.Received);
        Assert.Single(second.Received);
    }

    [Fact]
    public async Task Publish_DeliversOnlyToHandlersOfThatEventType()
    {
        var placed = new Collector<OrderPlaced>();
        var cancelled = new Collector<OrderCancelled>();
        var bus = CreateBus(services =>
        {
            services.AddSingleton<IEventHandler<OrderPlaced>>(placed);
            services.AddSingleton<IEventHandler<OrderCancelled>>(cancelled);
        });

        await bus.PublishAsync(new OrderCancelled(7));

        Assert.Empty(placed.Received);
        Assert.Equal([new OrderCancelled(7)], cancelled.Received);
    }

    [Fact]
    public async Task Publish_ABrokenHandler_DoesNotKeepTheEventFromTheOthers_AndThePublisherIsTold()
    {
        var healthy = new Collector<OrderPlaced>();
        var bus = CreateBus(services =>
        {
            services.AddSingleton<IEventHandler<OrderPlaced>, BrokenHandler>();
            services.AddSingleton<IEventHandler<OrderPlaced>>(healthy);
        });

        //the publisher learns that not everyone got the event, so it can publish again
        var failure = await Assert.ThrowsAsync<AggregateException>(() => bus.PublishAsync(new OrderPlaced(1)));

        Assert.IsType<InvalidOperationException>(Assert.Single(failure.InnerExceptions));
        //the handler after the broken one still got it
        Assert.Single(healthy.Received);
    }
}
