using Microsoft.EntityFrameworkCore;
using ResumeService.Application;
using ResumeService.Domain;

namespace ResumeService.Infrastructure;

public class ResumeDbContext : DbContext, IResumeDbContext
{
    public ResumeDbContext(DbContextOptions<ResumeDbContext> options) : base(options)
    {
    }

    public DbSet<Resume> Resumes => Set<Resume>();
    public DbSet<ApplicationCampaign> ApplicationCampaigns => Set<ApplicationCampaign>();
    public DbSet<JobApplication> JobApplications => Set<JobApplication>();
    public DbSet<JobApplicationEvent> JobApplicationEvents => Set<JobApplicationEvent>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        
        modelBuilder.Entity<Resume>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.UserId).IsRequired();
            entity.Property(e => e.StructuredContent).HasColumnType("jsonb");
        });

        modelBuilder.Entity<ApplicationCampaign>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.UserId).IsRequired();
            entity.HasMany(e => e.Applications)
                  .WithOne(e => e.Campaign)
                  .HasForeignKey(e => e.CampaignId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<JobApplication>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.JobDetails).HasColumnType("jsonb");
            entity.HasOne(e => e.Resume)
                  .WithMany()
                  .HasForeignKey(e => e.ResumeId)
                  .OnDelete(DeleteBehavior.SetNull);
            entity.HasMany(e => e.Events)
                  .WithOne(e => e.JobApplication)
                  .HasForeignKey(e => e.JobApplicationId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<JobApplicationEvent>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.MetadataJson).HasColumnType("jsonb");
        });
    }
}
