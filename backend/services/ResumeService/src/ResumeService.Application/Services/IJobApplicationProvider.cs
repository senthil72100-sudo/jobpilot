using System.Threading;
using System.Threading.Tasks;
using ResumeService.Domain;

namespace ResumeService.Application.Services;

public class ApplicationSubmissionResult
{
    public bool Success { get; set; }
    public string Status { get; set; } = "SUBMITTED"; // SUBMITTED, FAILED, REQUIRES_USER_ACTION, SKIPPED
    public string ExternalSubmissionId { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string? ErrorDetails { get; set; }
}

public interface IJobApplicationProvider
{
    string ProviderName { get; }
    Task<bool> CanApplyAsync(string jobUrlOrId, CancellationToken ct = default);
    Task<string> GetApplicationRequirementsAsync(string jobUrlOrId, CancellationToken ct = default);
    Task<ApplicationSubmissionResult> SubmitApplicationAsync(JobApplication application, CancellationToken ct = default);
    Task<string> GetApplicationStatusAsync(string externalApplicationId, CancellationToken ct = default);
}
