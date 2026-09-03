using System;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ResumeService.Application;
using ResumeService.Application.Services;
using ResumeService.Domain;

namespace ResumeService.Infrastructure.Services;

public class JobApplicationWorkerService : BackgroundService
{
    private readonly IJobApplicationQueue _queue;
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<JobApplicationWorkerService> _logger;
    private readonly SemaphoreSlim _concurrencySemaphore;
    public const int MaxConcurrentApplications = 3;

    public JobApplicationWorkerService(
        IJobApplicationQueue queue,
        IServiceProvider serviceProvider,
        ILogger<JobApplicationWorkerService> logger)
    {
        _queue = queue;
        _serviceProvider = serviceProvider;
        _logger = logger;
        _concurrencySemaphore = new SemaphoreSlim(MaxConcurrentApplications, MaxConcurrentApplications);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("[JobApplicationWorkerService] Background application worker started with MAX_CONCURRENT_APPLICATIONS = {Max}", MaxConcurrentApplications);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var appId = await _queue.DequeueApplicationAsync(stoppingToken);
                await _concurrencySemaphore.WaitAsync(stoppingToken);

                // Run application task asynchronously without blocking queue processing loop
                _ = Task.Run(async () =>
                {
                    try
                    {
                        await ProcessSingleApplicationAsync(appId, stoppingToken);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "[JobApplicationWorkerService] Error processing application {AppId}", appId);
                    }
                    finally
                    {
                        _concurrencySemaphore.Release();
                    }
                }, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[JobApplicationWorkerService] Error dequeuing application job.");
                await Task.Delay(1000, stoppingToken);
            }
        }
    }

    private async Task ProcessSingleApplicationAsync(Guid applicationId, CancellationToken ct)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IResumeDbContext>();
        var broadcaster = scope.ServiceProvider.GetService<ICampaignEventBroadcaster>();
        var applicationProvider = scope.ServiceProvider.GetRequiredService<IJobApplicationProvider>();

        var app = await db.JobApplications
            .Include(a => a.Campaign)
            .FirstOrDefaultAsync(a => a.Id == applicationId, ct);

        if (app == null) return;
        if (app.Status == "CANCELLED" || app.Status == "SUBMITTED") return;
        if (app.Status != "QUEUED" || app.Campaign?.Status != "SUBMITTING" || app.ResumeId == null ||
            string.IsNullOrWhiteSpace(app.JobId) || string.IsNullOrWhiteSpace(app.JobUrl) ||
            string.IsNullOrWhiteSpace(app.JobDetails))
        {
            _logger.LogWarning("Rejecting application {ApplicationId}: queue preconditions were not met.", applicationId);
            app.ErrorMessage = "Application queue preconditions were not met.";
            await UpdateStatusAndLogEventAsync("FAILED", "ApplicationFailed", app.ErrorMessage);
            await CheckAndUpdateCampaignStatusAsync(db, app.CampaignId, ct);
            return;
        }

        // Helper to record events & save
        async Task UpdateStatusAndLogEventAsync(string status, string eventType, string message, string? metadata = null)
        {
            app.Status = status;
            app.UpdatedAt = DateTime.UtcNow;

            var evt = new JobApplicationEvent
            {
                JobApplicationId = app.Id,
                CampaignId = app.CampaignId,
                UserId = app.Campaign?.UserId ?? "guest",
                EventType = eventType,
                Status = status,
                Message = message,
                MetadataJson = metadata ?? "{}",
                Timestamp = DateTime.UtcNow
            };

            db.JobApplicationEvents.Add(evt);
            await db.SaveChangesAsync(ct);

            broadcaster?.BroadcastEvent(evt);
        }

        try
        {
            // 1. STARTING
            await UpdateStatusAndLogEventAsync("STARTING", "ApplicationStarted", $"Started processing job application for '{app.JobTitle}' at {app.Company}");
            await Task.Delay(1200, ct);

            // Check if application was cancelled in the meantime
            var checkState = await db.JobApplications.AsNoTracking().FirstOrDefaultAsync(a => a.Id == applicationId, ct);
            if (checkState?.Status == "CANCELLED") return;

            // 2. RUNNING (Resume Selection & Match Validation)
            await UpdateStatusAndLogEventAsync("RUNNING", "ResumeSelected", $"Selected candidate profile & tailored resume (Match Score: {app.MatchScore}%)");
            await Task.Delay(1500, ct);

            // 3. FORM_FILLING (Automated Portal Entry)
            await UpdateStatusAndLogEventAsync("FORM_FILLING", "FormStarted", $"Filling application fields for {app.Company} portal");
            await Task.Delay(1800, ct);

            // 4. SUBMITTING
            await UpdateStatusAndLogEventAsync("SUBMITTING", "SubmissionStarted", $"Submitting application package to {app.Company}");
            if (!await applicationProvider.CanApplyAsync(app.JobUrl, ct))
            {
                app.ErrorMessage = $"{applicationProvider.ProviderName} cannot submit this job URL.";
                await UpdateStatusAndLogEventAsync("FAILED", "ApplicationFailed", app.ErrorMessage);
                await CheckAndUpdateCampaignStatusAsync(db, app.CampaignId, ct);
                return;
            }

            var submissionResult = await applicationProvider.SubmitApplicationAsync(app, ct);
            if (submissionResult.Success && submissionResult.Status == "SUBMITTED" && !string.IsNullOrWhiteSpace(submissionResult.ExternalSubmissionId))
            {
                app.ExternalSubmissionId = submissionResult.ExternalSubmissionId;
                app.ErrorMessage = null;
                await UpdateStatusAndLogEventAsync("SUBMITTED", "ApplicationSubmitted", submissionResult.Message);
            }
            else if (submissionResult.Status == "REQUIRES_USER_ACTION")
            {
                app.UserActionDetails = submissionResult.Message;
                await UpdateStatusAndLogEventAsync("WAITING_FOR_USER", "UserInputRequested", submissionResult.Message);
            }
            else
            {
                app.ErrorMessage = string.IsNullOrWhiteSpace(submissionResult.ErrorDetails)
                    ? submissionResult.Message
                    : submissionResult.ErrorDetails;
                await UpdateStatusAndLogEventAsync("FAILED", "ApplicationFailed", $"Application failed: {app.ErrorMessage}");
            }

            // 5. Refresh campaign status only after a verified provider result.
            await CheckAndUpdateCampaignStatusAsync(db, app.CampaignId, ct);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed application execution for {Id}", applicationId);
            app.ErrorMessage = ex.Message;
            await UpdateStatusAndLogEventAsync("FAILED", "ApplicationFailed", $"Unexpected error: {ex.Message}");
            await CheckAndUpdateCampaignStatusAsync(db, app.CampaignId, ct);
        }
    }

    private static async Task CheckAndUpdateCampaignStatusAsync(IResumeDbContext db, Guid campaignId, CancellationToken ct)
    {
        var campaign = await db.ApplicationCampaigns
            .Include(c => c.Applications)
            .FirstOrDefaultAsync(c => c.Id == campaignId, ct);

        if (campaign == null) return;

        var apps = campaign.Applications.ToList();
        var allDone = apps.Count > 0 && apps.All(a => a.Status == "SUBMITTED" || a.Status == "FAILED" ||
            a.Status == "CANCELLED" || a.Status == "WAITING_FOR_USER" || a.Status == "REJECTED" || a.Status == "SKIPPED");

        if (allDone)
        {
            if (apps.All(a => a.Status == "SUBMITTED"))
            {
                campaign.Status = "COMPLETED";
            }
            else if (apps.Any(a => a.Status == "WAITING_FOR_USER"))
            {
                campaign.Status = "WAITING_FOR_USER";
            }
            else if (apps.Any(a => a.Status == "SUBMITTED"))
            {
                campaign.Status = "PARTIALLY_COMPLETED";
            }
            else
            {
                campaign.Status = "FAILED";
            }
            campaign.UpdatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
        }
    }
}
