using System;
using System.Threading;
using System.Threading.Tasks;

namespace ResumeService.Application.Services;

public interface IJobApplicationQueue
{
    ValueTask QueueApplicationAsync(Guid applicationId, CancellationToken ct = default);
    ValueTask<Guid> DequeueApplicationAsync(CancellationToken ct = default);
}
