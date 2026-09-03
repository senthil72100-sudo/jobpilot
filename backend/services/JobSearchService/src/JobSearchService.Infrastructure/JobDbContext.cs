using Microsoft.EntityFrameworkCore;
using JobSearchService.Application;
using JobSearchService.Domain;

namespace JobSearchService.Infrastructure;

public class JobDbContext : DbContext, IJobDbContext
{
    public JobDbContext(DbContextOptions<JobDbContext> options) : base(options) { }

    public DbSet<Job> Jobs => Set<Job>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Job>(builder =>
        {
            builder.HasKey(j => j.Id);
            builder.Property(j => j.Title).IsRequired().HasMaxLength(256);
            builder.Property(j => j.Company).IsRequired().HasMaxLength(256);
            builder.Property(j => j.Source).IsRequired().HasMaxLength(128);
        });
    }
}
