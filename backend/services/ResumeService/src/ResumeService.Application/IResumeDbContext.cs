using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using ResumeService.Domain;

namespace ResumeService.Application;

public interface IResumeDbContext
{
    DbSet<Resume> Resumes { get; }
    DbSet<ApplicationCampaign> ApplicationCampaigns { get; }
    DbSet<JobApplication> JobApplications { get; }
    DbSet<JobApplicationEvent> JobApplicationEvents { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
