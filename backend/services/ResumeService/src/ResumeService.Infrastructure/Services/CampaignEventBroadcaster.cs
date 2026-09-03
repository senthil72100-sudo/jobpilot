using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using ResumeService.Application.Services;
using ResumeService.Domain;

namespace ResumeService.Infrastructure.Services;

public class CampaignEventBroadcaster : ICampaignEventBroadcaster
{
    private readonly ConcurrentDictionary<Guid, ConcurrentBag<Channel<JobApplicationEvent>>> _subscribers = new();

    public void BroadcastEvent(JobApplicationEvent appEvent)
    {
        if (_subscribers.TryGetValue(appEvent.CampaignId, out var channels))
        {
            foreach (var channel in channels)
            {
                channel.Writer.TryWrite(appEvent);
            }
        }
    }

    public async IAsyncEnumerable<JobApplicationEvent> SubscribeAsync(Guid campaignId, [EnumeratorCancellation] CancellationToken ct = default)
    {
        var channel = Channel.CreateUnbounded<JobApplicationEvent>();
        var bag = _subscribers.GetOrAdd(campaignId, _ => new ConcurrentBag<Channel<JobApplicationEvent>>());
        bag.Add(channel);

        try
        {
            while (!ct.IsCancellationRequested && await channel.Reader.WaitToReadAsync(ct))
            {
                while (channel.Reader.TryRead(out var ev))
                {
                    yield return ev;
                }
            }
        }
        finally
        {
            channel.Writer.TryComplete();
        }
    }
}
