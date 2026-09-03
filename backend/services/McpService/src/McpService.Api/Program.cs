using McpService.Application;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddHttpClient();

builder.Services.AddScoped<IMcpService, McpService.Application.McpService>();

var app = builder.Build();

app.MapControllers();

app.Run();
