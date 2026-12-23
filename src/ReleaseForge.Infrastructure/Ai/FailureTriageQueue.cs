using System.Threading.Channels;
using ReleaseForge.Application.Ports;

namespace ReleaseForge.Infrastructure.Ai;

/// <summary>In-process queue of insight ids that wait for the AI worker.</summary>
internal sealed class FailureTriageQueue : IFailureTriageQueue
{
    private readonly Channel<Guid> _channel = Channel.CreateUnbounded<Guid>(
        new UnboundedChannelOptions { SingleReader = true });

    public ValueTask EnqueueAsync(Guid insightId, CancellationToken cancellationToken = default)
    {
        return _channel.Writer.WriteAsync(insightId, cancellationToken);
    }

    public IAsyncEnumerable<Guid> ReadAllAsync(CancellationToken cancellationToken)
    {
        return _channel.Reader.ReadAllAsync(cancellationToken);
    }
}
