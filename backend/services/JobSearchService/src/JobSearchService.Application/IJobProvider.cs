using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using JobSearchService.Domain;

namespace JobSearchService.Application;

public interface IJobProvider
{
    string SourceName { get; }
    Task<IEnumerable<Job>> SearchJobsAsync(string query, int limit = 10, CancellationToken ct = default);
}
