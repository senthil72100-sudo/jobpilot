using Microsoft.EntityFrameworkCore;
using JobSearchService.Application;
using JobSearchService.Infrastructure;
using JobSearchService.Infrastructure.Providers;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddHttpClient();

// Database
var connStr = builder.Configuration.GetConnectionString("DefaultConnection") 
    ?? "Host=localhost;Port=5432;Database=job_db;Username=jobpilot;Password=jobpilot_dev_pass";

builder.Services.AddDbContext<JobDbContext>(options =>
    options.UseNpgsql(connStr));

builder.Services.AddScoped<IJobDbContext>(provider => provider.GetRequiredService<JobDbContext>());

// Providers and Services
// MockJobProvider is excluded from production: it returns hardcoded fake jobs with mockjobs.com URLs.
// Only TavilyJobProvider (real external search) is active. If TAVILY_API_KEY is not configured,
// SearchAsync falls back to the DB (previously indexed jobs) before returning empty results.
builder.Services.AddScoped<IJobProvider, TavilyJobProvider>();
builder.Services.AddScoped<IJobSearchService, JobSearchService.Application.JobSearchService>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<JobDbContext>();
    db.Database.EnsureCreated();
    try
    {
        db.Database.ExecuteSqlRaw("CREATE EXTENSION IF NOT EXISTS vector;");
        db.Database.ExecuteSqlRaw("ALTER TABLE \"Jobs\" ADD COLUMN IF NOT EXISTS \"Embedding\" vector(768);");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Error executing pgvector initialization: {ex.Message}");
    }
}

app.MapControllers();

app.Run();
