using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using JobSearchService.Domain;

namespace JobSearchService.Application;

public interface IJobDbContext
{
    DbSet<Job> Jobs { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
