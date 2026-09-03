using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using ProfileService.Domain;

namespace ProfileService.Application;

public interface IProfileDbContext
{
    DbSet<CandidateProfile> CandidateProfiles { get; }
    DbSet<Education> Educations { get; }
    DbSet<Experience> Experiences { get; }
    DbSet<Project> Projects { get; }
    DbSet<Certification> Certifications { get; }
    DbSet<ProfileLink> ProfileLinks { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
