using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using ResumeService.Domain;

namespace ResumeService.Application.Services;

public class MockJobApplicationProvider : IJobApplicationProvider
{
    private readonly ILogger<MockJobApplicationProvider> _logger;

    public MockJobApplicationProvider(ILogger<MockJobApplicationProvider> logger)
    {
        _logger = logger;
    }

    public string ProviderName => "MockJobApplicationProvider";

    public Task<bool> CanApplyAsync(string jobUrlOrId, CancellationToken ct = default)
    {
        // Support all internal and mock job application targets
        return Task.FromResult(true);
    }

    public Task<string> GetApplicationRequirementsAsync(string jobUrlOrId, CancellationToken ct = default)
    {
        return Task.FromResult("{\"required_documents\":[\"Resume\"],\"custom_questions\":[]}");
    }

    public Task<ApplicationSubmissionResult> SubmitApplicationAsync(JobApplication application, CancellationToken ct = default)
    {
        // Idempotency check: Do not re-submit an already submitted application
        if (application.Status == "SUBMITTED")
        {
            _logger.LogInformation("Job application {AppId} for {Company} is already SUBMITTED. Skipping duplicate submission.", application.Id, application.Company);
            return Task.FromResult(new ApplicationSubmissionResult
            {
                Success = true,
                Status = "SUBMITTED",
                ExternalSubmissionId = $"SUB-{application.Id.ToString()[..8].ToUpper()}",
                Message = "Application was already submitted previously (idempotent)."
            });
        }

        // Validate state transition: Rejected or skipped applications should not be submitted
        if (application.Status == "REJECTED" || application.Status == "SKIPPED")
        {
            return Task.FromResult(new ApplicationSubmissionResult
            {
                Success = false,
                Status = application.Status,
                Message = $"Application is marked as {application.Status} and cannot be submitted."
            });
        }

        if (application.JobTitle.Contains("FAIL_TEST", StringComparison.OrdinalIgnoreCase) ||
            application.Company.Contains("FAIL_TEST", StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult(new ApplicationSubmissionResult
            {
                Success = false,
                Status = "FAILED",
                Message = "Provider submission timeout: Target employer ATS portal rejected payload.",
                ErrorDetails = "Provider rejected the application payload."
            });
        }

        if (application.JobTitle.Contains("REQUIRE_USER", StringComparison.OrdinalIgnoreCase) ||
            application.JobDetails.Contains("verification_required", StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult(new ApplicationSubmissionResult
            {
                Success = false,
                Status = "REQUIRES_USER_ACTION",
                Message = "Employer requires 2FA verification code sent to the candidate email."
            });
        }

        // Simulate application execution with realistic audit tracking
        _logger.LogInformation("Executing submission for job {JobTitle} at {Company} (ID: {AppId})", application.JobTitle, application.Company, application.Id);

        var subId = $"APP-EXEC-{Guid.NewGuid().ToString()[..8].ToUpper()}";
        return Task.FromResult(new ApplicationSubmissionResult
        {
            Success = true,
            Status = "SUBMITTED",
            ExternalSubmissionId = subId,
            Message = $"Successfully submitted application for {application.JobTitle} at {application.Company} via {ProviderName}."
        });
    }

    public Task<string> GetApplicationStatusAsync(string externalApplicationId, CancellationToken ct = default)
    {
        return Task.FromResult("SUBMITTED");
    }
}
