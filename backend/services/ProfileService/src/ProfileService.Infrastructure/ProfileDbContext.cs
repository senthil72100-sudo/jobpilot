using Microsoft.EntityFrameworkCore;
using ProfileService.Application;
using ProfileService.Domain;

namespace ProfileService.Infrastructure;

public class ProfileDbContext : DbContext, IProfileDbContext
{
    public ProfileDbContext(DbContextOptions<ProfileDbContext> options) : base(options) { }

    public DbSet<CandidateProfile> CandidateProfiles => Set<CandidateProfile>();
    public DbSet<Education> Educations => Set<Education>();
    public DbSet<Experience> Experiences => Set<Experience>();
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<Certification> Certifications => Set<Certification>();
    public DbSet<ProfileLink> ProfileLinks => Set<ProfileLink>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<CandidateProfile>(builder =>
        {
            builder.HasKey(p => p.Id);
            builder.HasIndex(p => p.UserId).IsUnique();
            
            builder.HasMany(p => p.EducationList)
                .WithOne()
                .HasForeignKey(e => e.CandidateProfileId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasMany(p => p.ExperienceList)
                .WithOne()
                .HasForeignKey(e => e.CandidateProfileId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasMany(p => p.ProjectList)
                .WithOne()
                .HasForeignKey(pr => pr.CandidateProfileId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasMany(p => p.CertificationList)
                .WithOne()
                .HasForeignKey(c => c.CandidateProfileId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasMany(p => p.LinkList)
                .WithOne()
                .HasForeignKey(l => l.CandidateProfileId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Education>().HasKey(e => e.Id);
        modelBuilder.Entity<Experience>().HasKey(e => e.Id);
        modelBuilder.Entity<Project>().HasKey(pr => pr.Id);
        modelBuilder.Entity<Certification>().HasKey(c => c.Id);
        modelBuilder.Entity<ProfileLink>().HasKey(l => l.Id);
    }
}
