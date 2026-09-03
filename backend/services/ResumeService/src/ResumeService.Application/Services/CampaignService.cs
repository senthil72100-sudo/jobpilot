using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ResumeService.Domain;

namespace ResumeService.Application.Services;

public class CampaignService : ICampaignService
{
    private readonly IResumeDbContext _db;
    private readonly IJobApplicationQueue _queue;
    private readonly ICampaignEventBroadcaster? _broadcaster;
    private readonly ILogger<CampaignService> _logger;

    public CampaignService(
        IResumeDbContext db,
        IJobApplicationQueue queue,
        ILogger<CampaignService> logger,
        ICampaignEventBroadcaster? broadcaster = null)
    {
        _db = db;
        _queue = queue;
        _logger = logger;
        _broadcaster = broadcaster;
    }

    public async Task<ApplicationCampaign> CreateCampaignAsync(string userId, string title, int count, CancellationToken ct = default)
    {
        var campaign = new ApplicationCampaign
        {
            UserId = userId,
            Title = title,
            RequestedJobCount = count,
            Status = "SEARCHING"
        };
        
        _db.ApplicationCampaigns.Add(campaign);
        await _db.SaveChangesAsync(ct);
        return campaign;
    }

    public async Task<ApplicationCampaign?> GetCampaignAsync(Guid id, CancellationToken ct = default)
    {
        return await _db.ApplicationCampaigns
            .Include(c => c.Applications)
            .FirstOrDefaultAsync(c => c.Id == id, ct);
    }

    public async Task<List<ApplicationCampaign>> GetUserCampaignsAsync(string userId, CancellationToken ct = default)
    {
        return await _db.ApplicationCampaigns
            .Where(c => c.UserId == userId)
            .OrderByDescending(c => c.CreatedAt)
            .ToListAsync(ct);
    }

    public async Task<ApplicationCampaign> UpdateCampaignStatusAsync(Guid id, string status, CancellationToken ct = default)
    {
        var campaign = await GetCampaignAsync(id, ct) ?? throw new Exception("Campaign not found");
        var requestedStatus = status?.Trim().ToUpperInvariant();
        switch (requestedStatus)
        {
            case "READY_FOR_APPROVAL" when campaign.Applications.Any(IsValidDiscoveredApplication):
                campaign.Status = requestedStatus;
                break;
            case "PAUSED" when campaign.Applications.Any(a => a.Status is "QUEUED" or "STARTING" or "RUNNING" or "FORM_FILLING"):
                campaign.Status = requestedStatus;
                break;
            default:
                throw new InvalidOperationException("The requested campaign status is not valid for its current jobs.");
        }
        campaign.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return campaign;
    }

    public async Task<JobApplication> AddJobToCampaignAsync(Guid campaignId, string jobId, string jobUrl, string jobTitle, string company, int matchScore, string jobDetails, CancellationToken ct = default)
    {
        var campaign = await _db.ApplicationCampaigns.FindAsync(new object[] { campaignId }, ct) 
                       ?? throw new Exception("Campaign not found");

        if (string.IsNullOrWhiteSpace(jobId) || string.IsNullOrWhiteSpace(jobUrl) ||
            string.IsNullOrWhiteSpace(jobTitle) || string.IsNullOrWhiteSpace(company) ||
            string.IsNullOrWhiteSpace(jobDetails))
        {
            throw new InvalidOperationException("A campaign job requires an ID, accessible URL, title, company, and full job details.");
        }

        var app = new JobApplication
        {
            CampaignId = campaignId,
            JobId = jobId,
            JobUrl = jobUrl,
            JobTitle = jobTitle,
            Company = company,
            MatchScore = matchScore,
            JobDetails = jobDetails,
            Status = "DISCOVERED"
        };
        
        _db.JobApplications.Add(app);
        campaign.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return app;
    }

    public async Task<List<JobApplication>> GetCampaignJobsAsync(Guid campaignId, CancellationToken ct = default)
    {
        return await _db.JobApplications
            .Where(a => a.CampaignId == campaignId)
            .ToListAsync(ct);
    }

    public async Task<JobApplication> UpdateJobApplicationStatusAsync(Guid jobId, string status, CancellationToken ct = default)
    {
        var app = await _db.JobApplications.FindAsync(new object[] { jobId }, ct) ?? throw new Exception("Job Application not found");
        var requestedStatus = status?.Trim().ToUpperInvariant();
        if (requestedStatus is not ("REJECTED" or "CANCELLED"))
        {
            throw new InvalidOperationException("Application status changes are limited to rejection or cancellation; provider confirmation controls submission status.");
        }

        app.Status = requestedStatus;
        app.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return app;
    }

    public async Task ApproveJobsAsync(Guid campaignId, List<Guid> approvedJobIds, CancellationToken ct = default)
    {
        var apps = await _db.JobApplications.Where(a => a.CampaignId == campaignId).ToListAsync(ct);
        if (apps.Count == 0)
        {
            throw new InvalidOperationException("At least one valid discovered job is required before approval.");
        }
        if (approvedJobIds == null || approvedJobIds.Count == 0)
        {
            throw new InvalidOperationException("At least one job must be explicitly selected and approved.");
        }
        if (approvedJobIds.Distinct().Count() != approvedJobIds.Count || approvedJobIds.Any(id => apps.All(app => app.Id != id)))
        {
            throw new InvalidOperationException("Every approved job must belong to this campaign.");
        }

        foreach (var app in apps)
        {
            if (approvedJobIds.Contains(app.Id))
            {
                if (!IsValidDiscoveredApplication(app) || app.Status is "REJECTED" or "SUBMITTED")
                {
                    throw new InvalidOperationException("Only valid, unsubmitted campaign jobs can be approved.");
                }
                app.Status = "APPROVED";
            }
            else
            {
                app.Status = "REJECTED";
            }
            app.UpdatedAt = DateTime.UtcNow;
        }
        
        var campaign = await _db.ApplicationCampaigns.FindAsync(new object[] { campaignId }, ct);
        if (campaign != null)
        {
            campaign.Status = "READY_TO_SUBMIT";
            campaign.UpdatedAt = DateTime.UtcNow;
        }
        
        await _db.SaveChangesAsync(ct);
    }

    public async Task<List<JobApplication>> SubmitApprovedCampaignAsync(Guid campaignId, List<Guid>? selectedJobIds = null, CancellationToken ct = default)
    {
        var campaign = await GetCampaignAsync(campaignId, ct) ?? throw new Exception("Campaign not found");
        var apps = await _db.JobApplications.Where(a => a.CampaignId == campaignId).ToListAsync(ct);
        if (campaign.Status != "READY_TO_SUBMIT")
        {
            throw new InvalidOperationException("The campaign has not received explicit approval for submission.");
        }
        if (selectedJobIds == null || selectedJobIds.Count == 0)
        {
            throw new InvalidOperationException("At least one explicitly approved job must be selected for submission.");
        }
        if (selectedJobIds.Distinct().Count() != selectedJobIds.Count || selectedJobIds.Any(id => apps.All(app => app.Id != id)))
        {
            throw new InvalidOperationException("Every selected job must belong to this campaign.");
        }

        var selectedApps = apps.Where(app => selectedJobIds.Contains(app.Id)).ToList();
        if (selectedApps.Count == 0 || selectedApps.Any(app => app.Status != "APPROVED" || !IsValidDiscoveredApplication(app)))
        {
            throw new InvalidOperationException("Only selected, approved, valid jobs may be submitted.");
        }

        campaign.Status = "SUBMITTING";
        campaign.UpdatedAt = DateTime.UtcNow;

        // ── TRUE PARALLEL: Queue all applications simultaneously using Task.WhenAll ──
        var queueTasks = selectedApps.Select(async app =>
        {
            app.Status = "QUEUED";
            app.UpdatedAt = DateTime.UtcNow;

            var evt = new JobApplicationEvent
            {
                JobApplicationId = app.Id,
                CampaignId = campaignId,
                UserId = campaign.UserId,
                EventType = "ApplicationQueued",
                Status = "QUEUED",
                Message = $"Queued application for '{app.JobTitle}' at {app.Company}",
                Timestamp = DateTime.UtcNow
            };

            _db.JobApplicationEvents.Add(evt);
            _broadcaster?.BroadcastEvent(evt);

            await _queue.QueueApplicationAsync(app.Id, ct);
        });

        await Task.WhenAll(queueTasks);
        await _db.SaveChangesAsync(ct);

        _logger.LogInformation("Campaign {CampaignId}: {Count} applications queued in parallel", campaignId, selectedApps.Count);
        return apps;
    }

    private static bool IsValidDiscoveredApplication(JobApplication app) =>
        !string.IsNullOrWhiteSpace(app.JobId) &&
        !string.IsNullOrWhiteSpace(app.JobUrl) &&
        !string.IsNullOrWhiteSpace(app.JobTitle) &&
        !string.IsNullOrWhiteSpace(app.Company) &&
        !string.IsNullOrWhiteSpace(app.JobDetails);

    public async Task PauseCampaignAsync(Guid campaignId, CancellationToken ct = default)
    {
        var campaign = await GetCampaignAsync(campaignId, ct) ?? throw new Exception("Campaign not found");
        campaign.Status = "PAUSED";
        campaign.UpdatedAt = DateTime.UtcNow;

        var apps = await _db.JobApplications.Where(a => a.CampaignId == campaignId && (a.Status == "QUEUED" || a.Status == "STARTING" || a.Status == "RUNNING")).ToListAsync(ct);
        foreach (var app in apps)
        {
            app.Status = "PAUSED";
            app.UpdatedAt = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync(ct);
    }

    public async Task ResumeCampaignAsync(Guid campaignId, CancellationToken ct = default)
    {
        var campaign = await GetCampaignAsync(campaignId, ct) ?? throw new Exception("Campaign not found");
        campaign.Status = "SUBMITTING";
        campaign.UpdatedAt = DateTime.UtcNow;

        var apps = await _db.JobApplications.Where(a => a.CampaignId == campaignId && (a.Status == "PAUSED" || a.Status == "FAILED")).ToListAsync(ct);
        foreach (var app in apps)
        {
            app.Status = "QUEUED";
            app.UpdatedAt = DateTime.UtcNow;
            await _queue.QueueApplicationAsync(app.Id, ct);
        }

        await _db.SaveChangesAsync(ct);
    }

    public async Task CancelJobApplicationAsync(Guid applicationId, CancellationToken ct = default)
    {
        var app = await _db.JobApplications.FindAsync(new object[] { applicationId }, ct) ?? throw new Exception("Job Application not found");
        app.Status = "CANCELLED";
        app.UpdatedAt = DateTime.UtcNow;

        var evt = new JobApplicationEvent
        {
            JobApplicationId = app.Id,
            CampaignId = app.CampaignId,
            UserId = "user",
            EventType = "ApplicationCancelled",
            Status = "CANCELLED",
            Message = $"Cancelled application for '{app.JobTitle}' at {app.Company}",
            Timestamp = DateTime.UtcNow
        };
        _db.JobApplicationEvents.Add(evt);
        await _db.SaveChangesAsync(ct);
        _broadcaster?.BroadcastEvent(evt);
    }

    public async Task RetryJobApplicationAsync(Guid applicationId, CancellationToken ct = default)
    {
        var app = await _db.JobApplications.FindAsync(new object[] { applicationId }, ct) ?? throw new Exception("Job Application not found");
        app.Status = "QUEUED";
        app.AttemptCount += 1;
        app.ErrorMessage = null;
        app.UpdatedAt = DateTime.UtcNow;

        var evt = new JobApplicationEvent
        {
            JobApplicationId = app.Id,
            CampaignId = app.CampaignId,
            UserId = "user",
            EventType = "ApplicationRetried",
            Status = "QUEUED",
            Message = $"Retrying application attempt #{app.AttemptCount} for '{app.JobTitle}' at {app.Company}",
            Timestamp = DateTime.UtcNow
        };
        _db.JobApplicationEvents.Add(evt);
        await _db.SaveChangesAsync(ct);
        _broadcaster?.BroadcastEvent(evt);

        await _queue.QueueApplicationAsync(app.Id, ct);
    }

    public async Task<List<JobApplicationEvent>> GetCampaignEventsAsync(Guid campaignId, CancellationToken ct = default)
    {
        return await _db.JobApplicationEvents
            .Where(e => e.CampaignId == campaignId)
            .OrderBy(e => e.Timestamp)
            .ToListAsync(ct);
    }

    /// <summary>
    /// Generates application preview data for all approved jobs in a campaign.
    /// Extracts user profile data and creates per-job form pre-fills, cover letter drafts,
    /// and direct apply URLs.
    /// </summary>
    public async Task<List<JobApplication>> GenerateApplicationPreviewAsync(Guid campaignId, string userProfileJson, CancellationToken ct = default)
    {
        var apps = await _db.JobApplications
            .Where(a => a.CampaignId == campaignId && (a.Status == "APPROVED" || a.Status == "DISCOVERED" || a.Status == "READY_FOR_REVIEW"))
            .ToListAsync(ct);

        if (apps.Count == 0)
            throw new InvalidOperationException("No approved or discovered jobs found in this campaign.");

        // Parse user profile for form pre-fill data
        string firstName = "", lastName = "", email = "", phone = "", location = "", skills = "", summary = "";
        try
        {
            using var profileDoc = JsonDocument.Parse(string.IsNullOrWhiteSpace(userProfileJson) ? "{}" : userProfileJson);
            var root = profileDoc.RootElement;
            firstName = TryGetStr(root, "firstName") ?? "";
            lastName = TryGetStr(root, "lastName") ?? "";
            email = TryGetStr(root, "email") ?? "";
            phone = TryGetStr(root, "phone") ?? "";
            location = TryGetStr(root, "location") ?? "";
            summary = TryGetStr(root, "summary") ?? TryGetStr(root, "headline") ?? "";

            // Extract skills from experience array
            if (root.TryGetProperty("experience", out var expArr) && expArr.ValueKind == JsonValueKind.Array)
            {
                var skillsList = new List<string>();
                foreach (var exp in expArr.EnumerateArray())
                {
                    var resp = TryGetStr(exp, "responsibilities") ?? "";
                    if (!string.IsNullOrEmpty(resp)) skillsList.Add(resp);
                }
                skills = string.Join("; ", skillsList);
            }
        }
        catch { }

        // Generate preview data for each job in parallel
        var previewTasks = apps.Select(async app =>
        {
            // Build form pre-fill JSON
            var formData = new
            {
                firstName,
                lastName,
                fullName = $"{firstName} {lastName}".Trim(),
                email,
                phone,
                location,
                currentTitle = summary,
                relevantSkills = skills,
                yearsOfExperience = "",
                linkedinUrl = "",
                portfolioUrl = "",
                availableStartDate = "Immediately",
                salaryExpectation = "",
                workAuthorization = "Yes",
                jobTitle = app.JobTitle,
                company = app.Company,
                applicationUrl = app.JobUrl
            };
            app.ApplicationFormData = JsonSerializer.Serialize(formData);

            // Generate cover letter draft
            app.CoverLetter = GenerateCoverLetterDraft(firstName, lastName, app.JobTitle, app.Company, skills, summary);

            // Build direct apply URL with pre-filled params
            app.DirectApplyUrl = BuildDirectApplyUrl(app.JobUrl, firstName, lastName, email, phone);

            app.Status = "READY_FOR_REVIEW";
            app.UpdatedAt = DateTime.UtcNow;

            var evt = new JobApplicationEvent
            {
                JobApplicationId = app.Id,
                CampaignId = campaignId,
                UserId = "system",
                EventType = "PreviewGenerated",
                Status = "READY_FOR_REVIEW",
                Message = $"Application preview generated for '{app.JobTitle}' at {app.Company}",
                Timestamp = DateTime.UtcNow
            };
            _db.JobApplicationEvents.Add(evt);
            _broadcaster?.BroadcastEvent(evt);

            await Task.CompletedTask;
        });

        await Task.WhenAll(previewTasks);
        await _db.SaveChangesAsync(ct);

        _logger.LogInformation("Campaign {CampaignId}: Generated application preview for {Count} jobs", campaignId, apps.Count);
        return apps;
    }

    public async Task<List<JobApplication>> GetApplicationPreviewAsync(Guid campaignId, CancellationToken ct = default)
    {
        return await _db.JobApplications
            .Where(a => a.CampaignId == campaignId && a.ApplicationFormData != null)
            .OrderByDescending(a => a.MatchScore)
            .ToListAsync(ct);
    }

    private static string GenerateCoverLetterDraft(string firstName, string lastName, string jobTitle, string company, string skills, string summary)
    {
        var name = $"{firstName} {lastName}".Trim();
        if (string.IsNullOrEmpty(name)) name = "[Your Name]";

        var summaryText = string.IsNullOrEmpty(summary) ? "With my technical background and professional experience" : summary;
        var skillsText = string.IsNullOrEmpty(skills) ? "My diverse skill set and hands-on experience" : $"My experience includes: {skills}";

        return $"Dear Hiring Manager at {company},\n\n" +
               $"I am writing to express my strong interest in the {jobTitle} position at {company}. {summaryText}, I am confident I can make meaningful contributions to your team.\n\n" +
               $"{skillsText} — which directly align with the requirements of this role.\n\n" +
               $"I am excited about the opportunity to bring my expertise to {company} and would welcome the chance to discuss how I can contribute to your team's success.\n\n" +
               $"Best regards,\n{name}";
    }

    private static string BuildDirectApplyUrl(string jobUrl, string firstName, string lastName, string email, string phone)
    {
        if (string.IsNullOrWhiteSpace(jobUrl)) return jobUrl ?? "";

        try
        {
            var uri = new Uri(jobUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? jobUrl : $"https://{jobUrl}");
            var separator = string.IsNullOrEmpty(uri.Query) ? "?" : "&";
            var @params = new List<string>();

            if (!string.IsNullOrEmpty(firstName)) @params.Add($"first_name={Uri.EscapeDataString(firstName)}");
            if (!string.IsNullOrEmpty(lastName)) @params.Add($"last_name={Uri.EscapeDataString(lastName)}");
            if (!string.IsNullOrEmpty(email)) @params.Add($"email={Uri.EscapeDataString(email)}");
            if (!string.IsNullOrEmpty(phone)) @params.Add($"phone={Uri.EscapeDataString(phone)}");

            if (@params.Count == 0) return jobUrl;
            return $"{jobUrl}{separator}{string.Join("&", @params)}";
        }
        catch
        {
            return jobUrl;
        }
    }

    private static string? TryGetStr(JsonElement element, string propertyName)
    {
        return element.ValueKind == JsonValueKind.Object &&
               element.TryGetProperty(propertyName, out var prop) &&
               prop.ValueKind == JsonValueKind.String
            ? prop.GetString()
            : null;
    }
}
