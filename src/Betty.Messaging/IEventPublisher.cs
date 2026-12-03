namespace Betty.Messaging;

public interface IEventPublisher
{
    // If a handler fails, the others are still told and the call then throws, so the publisher knows to publish again.
    // With a messageId, a handler that already handled that message is skipped.
    Task PublishAsync<TEvent>(TEvent @event, Guid? messageId = null, CancellationToken cancellationToken = default)
        where TEvent : notnull;
}
