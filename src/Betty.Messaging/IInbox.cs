namespace Betty.Messaging;

// Remembers which handler has handled which message, so a message that comes twice is handled once.
public interface IInbox
{
    Task<bool> HasHandledAsync(string handler, Guid messageId, CancellationToken cancellationToken = default);

    Task MarkHandledAsync(string handler, Guid messageId, CancellationToken cancellationToken = default);
}
