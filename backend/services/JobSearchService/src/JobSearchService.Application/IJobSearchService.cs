using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace JobSearchService.Application;

public interface IJobSearchService
{
    Task<IEnumerable<JobDto>> SearchAsync(JobSearchRequest request, CancellationToken ct = default);
    Task<JobDto> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<JobDto> FetchUrlAsync(string url, CancellationToken ct = default);
}
// Note: We can also add internal analytics/extracted details here.
