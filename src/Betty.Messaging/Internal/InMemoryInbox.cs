using System.Collections.Concurrent;

namespace Betty.Messaging.Internal;

internal sealed class InMemoryInbox : IInbox
{
    private readonly ConcurrentDictionary<(string Handler, Guid MessageId), bool> _handled = new();

    public Task<bool> HasHandledAsync(string handler, Guid messageId, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(_handled.ContainsKey((handler, messageId)));
    }

    public Task MarkHandledAsync(string handler, Guid messageId, CancellationToken cancellationToken = default)
    {
        _handled[(handler, messageId)] = true;

        return Task.CompletedTask;
    }
}
