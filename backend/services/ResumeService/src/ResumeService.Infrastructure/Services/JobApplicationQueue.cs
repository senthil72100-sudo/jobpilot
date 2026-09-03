using System;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using ResumeService.Application.Services;

namespace ResumeService.Infrastructure.Services;

public class JobApplicationQueue : IJobApplicationQueue
{
    private readonly Channel<Guid> _queue;

    public JobApplicationQueue()
    {
        var options = new UnboundedChannelOptions
        {
            SingleReader = false,
            SingleWriter = false
        };
        _queue = Channel.CreateUnbounded<Guid>(options);
    }

    public ValueTask QueueApplicationAsync(Guid applicationId, CancellationToken ct = default)
    {
        return _queue.Writer.WriteAsync(applicationId, ct);
    }

    public ValueTask<Guid> DequeueApplicationAsync(CancellationToken ct = default)
    {
        return _queue.Reader.ReadAsync(ct);
    }
}
