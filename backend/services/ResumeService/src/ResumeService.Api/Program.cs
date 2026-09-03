using Microsoft.EntityFrameworkCore;
using ResumeService.Application;
using ResumeService.Application.Services;
using ResumeService.Infrastructure;
using ResumeService.Infrastructure.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddHttpClient();

// Database configuration
var connStr = builder.Configuration.GetConnectionString("DefaultConnection") 
    ?? "Host=localhost;Port=5432;Database=resume_db;Username=jobpilot;Password=jobpilot_dev_pass";

builder.Services.AddDbContext<ResumeDbContext>(options =>
    options.UseNpgsql(connStr));

builder.Services.AddScoped<IResumeDbContext>(provider => provider.GetRequiredService<ResumeDbContext>());

builder.Services.AddSingleton<IJobApplicationQueue, JobApplicationQueue>();
builder.Services.AddSingleton<ICampaignEventBroadcaster, CampaignEventBroadcaster>();
builder.Services.AddHostedService<JobApplicationWorkerService>();

builder.Services.AddScoped<IJobApplicationProvider, MockJobApplicationProvider>();
builder.Services.AddScoped<ILlmService, GeminiLlmService>();
builder.Services.AddScoped<IResumeService, ResumeService.Application.Services.ResumeService>();
builder.Services.AddScoped<ICampaignService, CampaignService>();


var app = builder.Build();

// Auto-run DB migrations/Ensure Created
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ResumeDbContext>();
    db.Database.EnsureCreated();
    db.Database.ExecuteSqlRaw("ALTER TABLE \"Resumes\" ADD COLUMN IF NOT EXISTS \"AtsAnalysis\" text;");
    db.Database.ExecuteSqlRaw("ALTER TABLE \"Resumes\" ADD COLUMN IF NOT EXISTS \"CoverLetter\" text;");
    db.Database.ExecuteSqlRaw("ALTER TABLE \"Resumes\" ADD COLUMN IF NOT EXISTS \"ConfirmationToken\" text;");
    db.Database.ExecuteSqlRaw("ALTER TABLE \"Resumes\" ADD COLUMN IF NOT EXISTS \"ConfirmationTokenExpiresAt\" timestamp with time zone;");
}

app.MapControllers();

app.Run();
