using AiOrchestrator.Application;
using AiOrchestrator.Infrastructure;
using AiOrchestrator.Infrastructure.Providers;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddHttpClient();

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

builder.Services.AddSingleton<ISessionStateProvider, RedisStateProvider>();
builder.Services.AddScoped<ILLMProvider, GeminiProvider>();
builder.Services.AddScoped<IChatService, ChatService>();

var app = builder.Build();

app.UseCors();
app.MapControllers();

app.Run();
