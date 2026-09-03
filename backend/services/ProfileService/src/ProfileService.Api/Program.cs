using Microsoft.EntityFrameworkCore;
using ProfileService.Application;
using ProfileService.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();

var connStr = builder.Configuration.GetConnectionString("DefaultConnection") 
    ?? "Host=localhost;Port=5432;Database=profile_db;Username=jobpilot;Password=jobpilot_dev_pass";

builder.Services.AddDbContext<ProfileDbContext>(options =>
    options.UseNpgsql(connStr));

builder.Services.AddScoped<IProfileDbContext>(provider => provider.GetRequiredService<ProfileDbContext>());
builder.Services.AddScoped<ICandidateProfileService, CandidateProfileService>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ProfileDbContext>();
    db.Database.EnsureCreated();
}

app.MapControllers();

app.Run();
