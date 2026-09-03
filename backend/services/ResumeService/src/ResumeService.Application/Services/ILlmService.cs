using System.Threading;
using System.Threading.Tasks;

namespace ResumeService.Application.Services;

public interface ILlmService
{
    Task<string> GenerateJsonAsync(string systemPrompt, string userPrompt, CancellationToken ct = default);
}
