using System;
using System.Threading;
using System.Threading.Tasks;
using ResumeService.Domain;

namespace ResumeService.Application.Services;

public interface ICampaignEventBroadcaster
{
    void BroadcastEvent(JobApplicationEvent appEvent);
    IAsyncEnumerable<JobApplicationEvent> SubscribeAsync(Guid campaignId, CancellationToken ct = default);
}
