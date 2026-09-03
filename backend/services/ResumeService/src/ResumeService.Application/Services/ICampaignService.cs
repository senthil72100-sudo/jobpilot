using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using ResumeService.Domain;

namespace ResumeService.Application.Services;

public interface ICampaignService
{
    Task<ApplicationCampaign> CreateCampaignAsync(string userId, string title, int count, CancellationToken ct = default);
    Task<ApplicationCampaign?> GetCampaignAsync(Guid id, CancellationToken ct = default);
    Task<List<ApplicationCampaign>> GetUserCampaignsAsync(string userId, CancellationToken ct = default);
    Task<ApplicationCampaign> UpdateCampaignStatusAsync(Guid id, string status, CancellationToken ct = default);
    
    // Job Application operations within Campaign
    Task<JobApplication> AddJobToCampaignAsync(Guid campaignId, string jobId, string jobUrl, string jobTitle, string company, int matchScore, string jobDetails, CancellationToken ct = default);
    Task<List<JobApplication>> GetCampaignJobsAsync(Guid campaignId, CancellationToken ct = default);
    Task<JobApplication> UpdateJobApplicationStatusAsync(Guid jobId, string status, CancellationToken ct = default);
    Task ApproveJobsAsync(Guid campaignId, List<Guid> approvedJobIds, CancellationToken ct = default);
    Task<List<JobApplication>> SubmitApprovedCampaignAsync(Guid campaignId, List<Guid>? selectedJobIds = null, CancellationToken ct = default);

    // Dynamic campaign control operations
    Task PauseCampaignAsync(Guid campaignId, CancellationToken ct = default);
    Task ResumeCampaignAsync(Guid campaignId, CancellationToken ct = default);
    Task CancelJobApplicationAsync(Guid applicationId, CancellationToken ct = default);
    Task RetryJobApplicationAsync(Guid applicationId, CancellationToken ct = default);
    Task<List<JobApplicationEvent>> GetCampaignEventsAsync(Guid campaignId, CancellationToken ct = default);

    // Application preview & form pre-fill operations
    Task<List<JobApplication>> GenerateApplicationPreviewAsync(Guid campaignId, string userProfileJson, CancellationToken ct = default);
    Task<List<JobApplication>> GetApplicationPreviewAsync(Guid campaignId, CancellationToken ct = default);
}
