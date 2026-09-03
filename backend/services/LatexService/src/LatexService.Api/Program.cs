using LatexService.Application.Services;
using LatexService.Infrastructure.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();

builder.Services.AddScoped<ILatexCompiler, LocalLatexCompiler>();

var app = builder.Build();

app.MapControllers();

app.Run();
