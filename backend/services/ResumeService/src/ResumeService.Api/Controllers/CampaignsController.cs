using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using ResumeService.Application.Services;

namespace ResumeService.Api.Controllers;

[ApiController]
[Route("api/v1/campaigns")]
public class CampaignsController : ControllerBase
{
    private readonly ICampaignService _campaignService;
    private readonly ICampaignEventBroadcaster? _broadcaster;

    public CampaignsController(ICampaignService campaignService, ICampaignEventBroadcaster? broadcaster = null)
    {
        _campaignService = campaignService;
        _broadcaster = broadcaster;
    }

    private string GetUserId()
    {
        var userId = Request.Headers["X-User-Id"].ToString();
        if (string.IsNullOrEmpty(userId))
        {
            userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
                  ?? User.FindFirst("sub")?.Value;
        }
        return string.IsNullOrEmpty(userId) ? "guest-user-session" : userId;
    }

    [HttpPost]
    public async Task<IActionResult> CreateCampaign([FromBody] CreateCampaignRequest req, CancellationToken ct)
    {
        var campaign = await _campaignService.CreateCampaignAsync(GetUserId(), req.Title, req.Count, ct);
        return Ok(campaign);
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetCampaign(Guid id, CancellationToken ct)
    {
        var campaign = await _campaignService.GetCampaignAsync(id, ct);
        if (campaign == null) return NotFound();
        return Ok(campaign);
    }

    [HttpGet]
    public async Task<IActionResult> GetUserCampaigns(CancellationToken ct)
    {
        var campaigns = await _campaignService.GetUserCampaignsAsync(GetUserId(), ct);
        return Ok(campaigns);
    }

    [HttpPost("{id}/jobs")]
    public async Task<IActionResult> AddJobToCampaign(Guid id, [FromBody] AddJobRequest req, CancellationToken ct)
    {
        try
        {
            var job = await _campaignService.AddJobToCampaignAsync(id, req.JobId, req.JobUrl, req.JobTitle, req.Company, req.MatchScore, req.JobDetails, ct);
            return Ok(job);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPatch("{id}/status")]
    public async Task<IActionResult> UpdateCampaignStatus(Guid id, [FromBody] UpdateStatusRequest req, CancellationToken ct)
    {
        try
        {
            var campaign = await _campaignService.UpdateCampaignStatusAsync(id, req.Status, ct);
            return Ok(campaign);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }
    
    [HttpPatch("jobs/{jobId}/status")]
    public async Task<IActionResult> UpdateJobStatus(Guid jobId, [FromBody] UpdateStatusRequest req, CancellationToken ct)
    {
        try
        {
            var job = await _campaignService.UpdateJobApplicationStatusAsync(jobId, req.Status, ct);
            return Ok(job);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("{id}/approve")]
    public async Task<IActionResult> ApproveJobs(Guid id, [FromBody] ApproveJobsRequest req, CancellationToken ct)
    {
        try
        {
            await _campaignService.ApproveJobsAsync(id, req.ApprovedJobIds, ct);
            return Ok(new { campaignId = id, approvedJobIds = req.ApprovedJobIds });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("{id}/submit")]
    public async Task<IActionResult> SubmitCampaign(Guid id, [FromBody] SubmitCampaignRequest? req, CancellationToken ct)
    {
        try
        {
            var results = await _campaignService.SubmitApprovedCampaignAsync(id, req?.SelectedJobIds, ct);
            return Ok(new
            {
                campaignId = id,
                queuedApplicationIds = results.Where(result => result.Status == "QUEUED").Select(result => result.Id).ToList(),
                status = "SUBMISSION_QUEUED"
            });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("{id}/pause")]
    public async Task<IActionResult> PauseCampaign(Guid id, CancellationToken ct)
    {
        await _campaignService.PauseCampaignAsync(id, ct);
        return Ok(new { status = "PAUSED", campaignId = id });
    }

    [HttpPost("{id}/resume")]
    public async Task<IActionResult> ResumeCampaign(Guid id, CancellationToken ct)
    {
        await _campaignService.ResumeCampaignAsync(id, ct);
        return Ok(new { status = "RESUMED", campaignId = id });
    }

    [HttpPost("jobs/{jobId}/cancel")]
    public async Task<IActionResult> CancelJobApplication(Guid jobId, CancellationToken ct)
    {
        await _campaignService.CancelJobApplicationAsync(jobId, ct);
        return Ok(new { status = "CANCELLED", applicationId = jobId });
    }

    [HttpPost("jobs/{jobId}/retry")]
    public async Task<IActionResult> RetryJobApplication(Guid jobId, CancellationToken ct)
    {
        await _campaignService.RetryJobApplicationAsync(jobId, ct);
        return Ok(new { status = "QUEUED", applicationId = jobId });
    }

    [HttpGet("{id}/events")]
    public async Task<IActionResult> GetCampaignEvents(Guid id, CancellationToken ct)
    {
        var events = await _campaignService.GetCampaignEventsAsync(id, ct);
        return Ok(events);
    }

    [HttpGet("{id}/events/stream")]
    public async Task StreamCampaignEvents(Guid id, CancellationToken ct)
    {
        if (_broadcaster == null)
        {
            Response.StatusCode = 503;
            return;
        }

        Response.Headers.ContentType = "text/event-stream";
        Response.Headers.CacheControl = "no-cache";
        Response.Headers.Connection = "keep-alive";

        await foreach (var evt in _broadcaster.SubscribeAsync(id, ct))
        {
            var json = JsonSerializer.Serialize(evt);
            await Response.WriteAsync($"data: {json}\n\n", ct);
            await Response.Body.FlushAsync(ct);
        }
    }

    [HttpPost("{id}/preview")]
    public async Task<IActionResult> GenerateApplicationPreview(Guid id, [FromBody] GeneratePreviewRequest req, CancellationToken ct)
    {
        try
        {
            var apps = await _campaignService.GenerateApplicationPreviewAsync(id, req.UserProfileJson ?? "{}", ct);
            return Ok(new
            {
                campaignId = id,
                jobCount = apps.Count,
                applications = apps.Select(a => new
                {
                    applicationId = a.Id,
                    jobTitle = a.JobTitle,
                    company = a.Company,
                    jobUrl = a.JobUrl,
                    matchScore = a.MatchScore,
                    status = a.Status,
                    formData = a.ApplicationFormData,
                    coverLetter = a.CoverLetter,
                    directApplyUrl = a.DirectApplyUrl
                })
            });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet("{id}/preview")]
    public async Task<IActionResult> GetApplicationPreview(Guid id, CancellationToken ct)
    {
        var apps = await _campaignService.GetApplicationPreviewAsync(id, ct);
        return Ok(new
        {
            campaignId = id,
            jobCount = apps.Count,
            applications = apps.Select(a => new
            {
                applicationId = a.Id,
                jobTitle = a.JobTitle,
                company = a.Company,
                jobUrl = a.JobUrl,
                matchScore = a.MatchScore,
                status = a.Status,
                formData = a.ApplicationFormData,
                coverLetter = a.CoverLetter,
                directApplyUrl = a.DirectApplyUrl
            })
        });
    }
}

public class SubmitCampaignRequest
{
    public List<Guid>? SelectedJobIds { get; set; }
}

public class CreateCampaignRequest
{
    public string Title { get; set; } = string.Empty;
    public int Count { get; set; }
}

public class AddJobRequest
{
    public string JobId { get; set; } = string.Empty;
    public string JobUrl { get; set; } = string.Empty;
    public string JobTitle { get; set; } = string.Empty;
    public string Company { get; set; } = string.Empty;
    public int MatchScore { get; set; }
    public string JobDetails { get; set; } = string.Empty;
}

public class ApproveJobsRequest
{
    public List<Guid> ApprovedJobIds { get; set; } = new();
}

public class GeneratePreviewRequest
{
    public string? UserProfileJson { get; set; }
}
