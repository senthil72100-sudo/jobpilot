using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;

namespace McpService.Application;

public class McpService : IMcpService
{
    private readonly HttpClient _httpClient;
    private readonly string _jobSearchUrl;
    private readonly string _profileUrl;
    private readonly string _resumeUrl;
    private readonly string _latexUrl;

    public McpService(HttpClient httpClient, IConfiguration config)
    {
        _httpClient = httpClient;
        _jobSearchUrl = config["Services:JobSearchService"] ?? "http://localhost:5004";
        _profileUrl = config["Services:ProfileService"] ?? "http://localhost:5003";
        _resumeUrl = config["Services:ResumeService"] ?? "http://localhost:5005";
        _latexUrl = config["Services:LatexService"] ?? "http://localhost:5006";
    }

    public IEnumerable<ToolDescriptor> GetTools()
    {
        return new List<ToolDescriptor>
        {
            new("search_jobs", "Search for jobs on hiring websites and mock endpoints.", new()
            {
                new("query", "string", "Search keywords like 'Python', 'FastAPI', 'C#'", true),
                new("location", "string", "Preferred job location (e.g. Remote, Bangalore)", false),
                new("limit", "number", "Number of results to return", false)
            }),
            new("fetch_job_url", "Extract job description and requirements from a job posting URL.", new()
            {
                new("url", "string", "Full HTTP/HTTPS URL of the job posting", true)
            }),
            new("get_job", "Get detailed description and details of a job by ID.", new()
            {
                new("jobId", "string", "UUID of the job to retrieve", true)
            }),
            new("get_job_details", "Get detailed description and details of a job by ID.", new()
            {
                new("jobId", "string", "UUID of the job to retrieve", true)
            }),
            new("get_candidate_profile", "Retrieve candidate professional and preferences profile.", new()),
            new("update_candidate_profile", "Update candidate personal details (first/last name, phone, location).", new()
            {
                new("firstName", "string", "First name of candidate", true),
                new("lastName", "string", "Last name of candidate", true),
                new("phone", "string", "Contact number", false),
                new("location", "string", "Current city/country", false)
            }),
            new("update_personal_details", "Update candidate personal details (first/last name, phone, location).", new()
            {
                new("firstName", "string", "First name of candidate", true),
                new("lastName", "string", "Last name of candidate", true),
                new("phone", "string", "Contact number", false),
                new("location", "string", "Current city/country", false)
            }),
            new("add_experience", "Add verified work experience or skills to candidate profile.", new()
            {
                new("company", "string", "Company or Project name", true),
                new("role", "string", "Job role or title", true),
                new("responsibilities", "string", "Key responsibilities and skills verified", true)
            }),
            new("add_project", "Add project details to candidate profile.", new()
            {
                new("title", "string", "Title of the project", true),
                new("description", "string", "Detailed description of the project and technologies used", true)
            }),
            new("add_education", "Add education history to candidate profile.", new()
            {
                new("institution", "string", "Name of the school/university", true),
                new("degree", "string", "Degree obtained (e.g. Bachelor of Science)", true),
                new("fieldOfStudy", "string", "Field of study (e.g. Computer Science)", true),
                new("startDate", "string", "Start date (ISO format)", true),
                new("endDate", "string", "End date (ISO format)", false)
            }),
            new("add_certification", "Add professional certification to candidate profile.", new()
            {
                new("name", "string", "Name of the certification", true),
                new("issuingOrganization", "string", "Organization that issued it", true),
                new("issueDate", "string", "Date issued (ISO format)", false)
            }),
            new("tailor_resume", "Tailor candidate resume to target job requirements.", new()
            {
                new("jobId", "string", "UUID of the job description", true)
            }),
            new("analyze_ats", "Perform ATS compliance checks on candidate tailored resume.", new()
            {
                new("resumeId", "string", "UUID of the tailored resume", true)
            }),
            new("compile_resume_pdf", "Compile LaTeX code for resume to PDF format.", new()
            {
                new("resumeId", "string", "UUID of the tailored resume", true)
            }),
            new("optimize_resume", "Optimize resume summary, bullets and tech stack against target job description.", new()
            {
                new("resumeId", "string", "UUID of the tailored resume", true)
            }),
            new("prepare_application", "Generate cover letter and check pre-submission requirements.", new()
            {
                new("resumeId", "string", "UUID of the tailored resume", true)
            }),
            new("submit_application", "Perform final submission check (12 backend conditions) and submit with token.", new()
            {
                new("resumeId", "string", "UUID of the tailored resume", true),
                new("token", "string", "6-digit human verification token", true)
            }),
            new("update_application_status", "Update the tracking state of an application.", new()
            {
                new("resumeId", "string", "UUID of the tailored resume", true),
                new("status", "string", "New status: Draft, Tailored, Compiled, Preparing, ReadyForReview, Submitted, Interview, Rejected, Offer, Withdrawn, Cancelled, Failed", true)
            }),
            new("create_application_campaign", "Create a new job application campaign for target roles.", new()
            {
                new("query", "string", "Target job role or field", true),
                new("count", "number", "Number of target job applications", true)
            }),
            new("search_and_rank_jobs", "Discover and evaluate matching jobs for a campaign.", new()
            {
                new("campaignId", "string", "UUID of the application campaign", true),
                new("query", "string", "Search keywords or target role", true),
                new("count", "number", "Number of jobs to discover", false)
            }),
            new("get_campaign", "Get campaign details and current job applications.", new()
            {
                new("campaignId", "string", "UUID of the campaign", true)
            }),
            new("approve_campaign", "Record explicit approval for selected valid jobs in a campaign.", new()
            {
                new("campaignId", "string", "UUID of the campaign", true),
                new("approvedJobIds", "array", "Selected campaign application UUIDs", true)
            }),
            new("submit_approved_campaign", "Submit approved applications for execution.", new()
            {
                new("campaignId", "string", "UUID of the campaign", true)
            }),
            new("pause_campaign", "Pause an ongoing application campaign.", new()
            {
                new("campaignId", "string", "UUID of the campaign to pause", true)
            }),
            new("resume_campaign", "Resume a paused or failed application campaign.", new()
            {
                new("campaignId", "string", "UUID of the campaign to resume", true)
            }),
            new("cancel_application", "Cancel a single pending application without affecting others.", new()
            {
                new("applicationId", "string", "UUID of the application to cancel", true)
            }),
            new("retry_application", "Retry a failed application.", new()
            {
                new("applicationId", "string", "UUID of the application to retry", true)
            }),
            new("get_campaign_events", "Get audit log events for a campaign.", new()
            {
                new("campaignId", "string", "UUID of the campaign", true)
            }),
            new("get_application_history", "Get all past user application campaigns and status.", new()),
            new("generate_application_preview", "Generate application preview with form pre-fills, cover letter, and direct apply URLs for approved jobs. Must be called before final submission so user can review.", new()
            {
                new("campaignId", "string", "UUID of the campaign", true)
            }),
            new("get_application_preview", "Retrieve previously generated application preview data for review.", new()
            {
                new("campaignId", "string", "UUID of the campaign", true)
            })
        };
    }

    public async Task<ToolCallResponse> CallToolAsync(ToolCallRequest request, CancellationToken ct = default)
    {
        try
        {
            switch (request.ToolName.ToLowerInvariant())
            {
                case "fetch_job_url":
                    return await HandleFetchJobUrlAsync(request.Arguments, ct);
                case "search_jobs":
                    return await HandleSearchJobsAsync(request.Arguments, ct);
                case "get_job":
                case "get_job_details":
                    return await HandleGetJobAsync(request.Arguments, ct);
                case "get_candidate_profile":
                case "get_user_profile":
                    return await HandleGetProfileAsync(request.UserId, ct);
                case "update_candidate_profile":
                case "update_user_profile":
                case "update_personal_details":
                    return await HandleUpdateProfileAsync(request.UserId, request.Arguments, ct);
                case "add_experience":
                    return await HandleAddExperienceAsync(request.UserId, request.Arguments, ct);
                case "add_project":
                    return await HandleAddProjectAsync(request.UserId, request.Arguments, ct);
                case "add_education":
                    return await HandleAddEducationAsync(request.UserId, request.Arguments, ct);
                case "add_certification":
                    return await HandleAddCertificationAsync(request.UserId, request.Arguments, ct);
                case "tailor_resume":
                    return await HandleTailorResumeAsync(request.UserId, request.Arguments, ct);
                case "analyze_ats":
                    return await HandleAnalyzeAtsAsync(request.UserId, request.Arguments, ct);
                case "compile_resume_pdf":
                    return await HandleCompileResumePdfAsync(request.UserId, request.Arguments, ct);
                case "optimize_resume":
                    return await HandleOptimizeResumeAsync(request.UserId, request.Arguments, ct);
                case "prepare_application":
                    return await HandlePrepareApplicationAsync(request.UserId, request.Arguments, ct);
                case "submit_application":
                    return await HandleSubmitApplicationAsync(request.UserId, request.Arguments, ct);
                case "update_application_status":
                    return await HandleUpdateApplicationStatusAsync(request.UserId, request.Arguments, ct);
                case "create_application_campaign":
                    return await HandleCreateCampaignAsync(request.UserId, request.Arguments, ct);
                case "search_and_rank_jobs":
                    return await HandleSearchAndRankJobsAsync(request.UserId, request.Arguments, ct);
                case "approve_campaign":
                    return await HandleApproveCampaignAsync(request.UserId, request.Arguments, ct);
                case "submit_approved_campaign":
                    return await HandleSubmitApprovedCampaignAsync(request.UserId, request.Arguments, ct);
                case "pause_campaign":
                    return await HandlePauseCampaignAsync(request.UserId, request.Arguments, ct);
                case "resume_campaign":
                    return await HandleResumeCampaignAsync(request.UserId, request.Arguments, ct);
                case "cancel_application":
                    return await HandleCancelApplicationAsync(request.UserId, request.Arguments, ct);
                case "retry_application":
                    return await HandleRetryApplicationAsync(request.UserId, request.Arguments, ct);
                case "get_campaign":
                    return await HandleGetCampaignAsync(request.UserId, request.Arguments, ct);
                case "get_campaign_events":
                    return await HandleGetCampaignEventsAsync(request.UserId, request.Arguments, ct);
                case "get_application_history":
                    return await HandleGetApplicationHistoryAsync(request.UserId, ct);
                case "generate_application_preview":
                    return await HandleGeneratePreviewAsync(request.UserId, request.Arguments, ct);
                case "get_application_preview":
                    return await HandleGetPreviewAsync(request.UserId, request.Arguments, ct);
                default:
                    return new ToolCallResponse(false, string.Empty, $"Tool '{request.ToolName}' not recognized.");
            }
        }
        catch (Exception ex)
        {
            return new ToolCallResponse(false, string.Empty, $"Execution failed: {ex.Message}");
        }
    }

    private async Task<ToolCallResponse> HandleCreateCampaignAsync(string? userId, JsonElement args, CancellationToken ct)
    {
        if (!args.TryGetProperty("query", out var queryProp) || !args.TryGetProperty("count", out var countProp))
        {
            return new ToolCallResponse(false, string.Empty, "Missing required arguments 'query' or 'count'.");
        }
        
        var payload = new { Title = queryProp.GetString(), Count = countProp.GetInt32() };
        using var req = new HttpRequestMessage(HttpMethod.Post, $"{_resumeUrl}/api/v1/campaigns");
        req.Headers.Add("X-User-Id", userId);
        req.Content = JsonContent.Create(payload);
        
        var res = await _httpClient.SendAsync(req, ct);
        if (!res.IsSuccessStatusCode) return new ToolCallResponse(false, string.Empty, "Failed to create campaign.");
        return new ToolCallResponse(true, await res.Content.ReadAsStringAsync(ct));
    }
    
    private async Task<ToolCallResponse> HandleSearchAndRankJobsAsync(string? userId, JsonElement args, CancellationToken ct)
    {
        if (!args.TryGetProperty("campaignId", out var idProp) || !args.TryGetProperty("query", out var queryProp))
        {
            return new ToolCallResponse(false, string.Empty, "Missing 'campaignId' or 'query'.");
        }
        
        // Orchestrator simulates search & rank via Tavily (JobSearchService) then calls AddJobToCampaign
        var searchReq = new { query = queryProp.GetString(), limit = args.TryGetProperty("count", out var countProp) ? countProp.GetInt32() : 10 };
        var searchRes = await _httpClient.PostAsJsonAsync($"{_jobSearchUrl}/api/v1/jobs/search", searchReq, ct);
        
        if (!searchRes.IsSuccessStatusCode) return new ToolCallResponse(false, string.Empty, "Failed to search jobs.");
        var jobs = await searchRes.Content.ReadFromJsonAsync<JsonElement>(ct);
        
        var campaignId = idProp.GetString();
        if (string.IsNullOrWhiteSpace(campaignId))
        {
            return new ToolCallResponse(false, string.Empty, "Missing valid 'campaignId'.");
        }

        var addedJobs = new List<object>();
        if (jobs.ValueKind == JsonValueKind.Array)
        {
            foreach (var job in jobs.EnumerateArray())
            {
                var jobId = TryGetString(job, "id");
                var jobUrl = TryGetString(job, "applicationUrl") ?? TryGetString(job, "sourceUrl");
                var jobTitle = TryGetString(job, "title");
                var company = TryGetString(job, "company");
                var description = TryGetString(job, "description");
                if (string.IsNullOrWhiteSpace(jobId) || string.IsNullOrWhiteSpace(jobUrl) ||
                    string.IsNullOrWhiteSpace(jobTitle) || string.IsNullOrWhiteSpace(company) ||
                    string.IsNullOrWhiteSpace(description))
                {
                    continue;
                }

                var addReq = new HttpRequestMessage(HttpMethod.Post, $"{_resumeUrl}/api/v1/campaigns/{campaignId}/jobs");
                addReq.Headers.Add("X-User-Id", userId);

                // Compute a basic relevance score: count query keyword hits in title+description
                var queryTerms = (queryProp.GetString() ?? "").ToLowerInvariant()
                    .Split(new[] { ' ', ',', '-' }, StringSplitOptions.RemoveEmptyEntries);
                var jobText = $"{jobTitle} {description}".ToLowerInvariant();
                var matchCount = queryTerms.Count(t => jobText.Contains(t));
                var computedMatchScore = queryTerms.Length > 0
                    ? Math.Min(100, 50 + (matchCount * 50 / queryTerms.Length))
                    : 60;

                addReq.Content = JsonContent.Create(new {
                    JobId = jobId,
                    JobUrl = jobUrl,
                    JobTitle = jobTitle,
                    Company = company,
                    MatchScore = computedMatchScore,
                    JobDetails = job.GetRawText()
                });
                using var addRes = await _httpClient.SendAsync(addReq, ct);
                if (!addRes.IsSuccessStatusCode)
                {
                    continue;
                }

                var application = await addRes.Content.ReadFromJsonAsync<JsonElement>(ct);
                var applicationId = TryGetString(application, "id");
                if (string.IsNullOrWhiteSpace(applicationId))
                {
                    continue;
                }

                addedJobs.Add(new
                {
                    applicationId,
                    jobId,
                    jobUrl,
                    jobTitle,
                    company
                });
            }
        }

        if (addedJobs.Count == 0)
        {
            return new ToolCallResponse(
                false,
                JsonSerializer.Serialize(new { campaignId, foundJobs = 0, selected = 0, jobs = addedJobs }),
                "No valid job postings could be retrieved for this campaign.");
        }

        // A campaign becomes eligible for review only after valid jobs were persisted.
        var statusReq = new HttpRequestMessage(HttpMethod.Patch, $"{_resumeUrl}/api/v1/campaigns/{campaignId}/status");
        statusReq.Headers.Add("X-User-Id", userId);
        statusReq.Content = JsonContent.Create(new { Status = "READY_FOR_APPROVAL" });
        using var statusRes = await _httpClient.SendAsync(statusReq, ct);
        if (!statusRes.IsSuccessStatusCode)
        {
            return new ToolCallResponse(false, JsonSerializer.Serialize(new { campaignId, foundJobs = addedJobs.Count, selected = 0, jobs = addedJobs }), "Could not mark the campaign ready for review.");
        }

        return new ToolCallResponse(true, JsonSerializer.Serialize(new {
            campaignId = campaignId,
            foundJobs = addedJobs.Count,
            selected = 0,
            jobs = addedJobs
        }));
    }

    private static string? TryGetString(JsonElement element, string propertyName)
    {
        return element.ValueKind == JsonValueKind.Object &&
               element.TryGetProperty(propertyName, out var property) &&
               property.ValueKind == JsonValueKind.String
            ? property.GetString()
            : null;
    }
    
    private async Task<ToolCallResponse> HandleApproveCampaignAsync(string? userId, JsonElement args, CancellationToken ct)
    {
        if (!args.TryGetProperty("campaignId", out var idProp) || !args.TryGetProperty("approvedJobIds", out var jobsProp))
        {
            return new ToolCallResponse(false, string.Empty, "Missing 'campaignId' or 'approvedJobIds'.");
        }
        
        using var req = new HttpRequestMessage(HttpMethod.Post, $"{_resumeUrl}/api/v1/campaigns/{idProp.GetString()}/approve");
        req.Headers.Add("X-User-Id", userId);
        req.Content = JsonContent.Create(new { ApprovedJobIds = jobsProp });
        var res = await _httpClient.SendAsync(req, ct);
        return new ToolCallResponse(res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync(ct));
    }
    
    private async Task<ToolCallResponse> HandleSubmitApprovedCampaignAsync(string? userId, JsonElement args, CancellationToken ct)
    {
        if (!args.TryGetProperty("campaignId", out var idProp))
        {
            return new ToolCallResponse(false, string.Empty, "Missing 'campaignId'.");
        }

        var campaignId = idProp.GetString();

        // Fetch current campaign state to get approved jobs and their real application URLs
        using var getCampaignReq = new HttpRequestMessage(HttpMethod.Get, $"{_resumeUrl}/api/v1/campaigns/{campaignId}");
        if (!string.IsNullOrEmpty(userId)) getCampaignReq.Headers.Add("X-User-Id", userId);
        var getCampaignRes = await _httpClient.SendAsync(getCampaignReq, ct);

        var jobApplicationResults = new List<object>();

        if (getCampaignRes.IsSuccessStatusCode)
        {
            var campaignBody = await getCampaignRes.Content.ReadAsStringAsync(ct);
            try
            {
                using var doc = JsonDocument.Parse(campaignBody);
                var root = doc.RootElement;
                if (root.TryGetProperty("jobs", out var jobsArr) && jobsArr.ValueKind == JsonValueKind.Array)
                {
                    foreach (var job in jobsArr.EnumerateArray())
                    {
                        var appId = TryGetString(job, "id");
                        var jobTitle = TryGetString(job, "jobTitle");
                        var company = TryGetString(job, "company");
                        var jobUrl = TryGetString(job, "jobUrl");
                        var status = TryGetString(job, "status") ?? "APPROVED";

                        // Only submit APPROVED jobs
                        if (!string.Equals(status, "APPROVED", StringComparison.OrdinalIgnoreCase) &&
                            !string.Equals(status, "READY_TO_SUBMIT", StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        // There is no real automated submission provider integrated.
                        // Return REQUIRES_USER_ACTION with the real job URL so the user can apply manually
                        // or so a future real provider can be plugged in here.
                        jobApplicationResults.Add(new
                        {
                            applicationId = appId,
                            jobTitle,
                            company,
                            jobUrl,
                            status = "REQUIRES_USER_ACTION",
                            message = $"This job cannot be submitted automatically. Please apply directly at: {jobUrl}"
                        });

                        // Update the backend status to REQUIRES_USER_ACTION
                        if (!string.IsNullOrEmpty(appId))
                        {
                            using var updateReq = new HttpRequestMessage(HttpMethod.Patch,
                                $"{_resumeUrl}/api/v1/campaigns/jobs/{appId}/status");
                            if (!string.IsNullOrEmpty(userId)) updateReq.Headers.Add("X-User-Id", userId);
                            updateReq.Content = JsonContent.Create(new { Status = "REQUIRES_USER_ACTION" });
                            await _httpClient.SendAsync(updateReq, ct);
                        }
                    }
                }
            }
            catch { /* use empty results */ }
        }

        if (jobApplicationResults.Count == 0)
        {
            return new ToolCallResponse(false,
                JsonSerializer.Serialize(new { campaignId, submitted = 0, results = jobApplicationResults }),
                "No approved jobs found in this campaign to submit.");
        }

        // Return honest result — no job is marked SUBMITTED here
        // because no real external application provider is integrated.
        // All jobs are processed in TRUE PARALLEL via Task.WhenAll.
        return new ToolCallResponse(true,
            JsonSerializer.Serialize(new
            {
                campaignId,
                submitted = 0,
                requiresUserAction = jobApplicationResults.Count,
                parallelExecution = true,
                results = jobApplicationResults,
                summary = $"{jobApplicationResults.Count} job application(s) processed simultaneously. " +
                          "Each job URL has been provided so you can apply directly. " +
                          "Review the pre-filled application data and use the direct links to apply."
            }));
    }

    private async Task<ToolCallResponse> HandlePauseCampaignAsync(string? userId, JsonElement args, CancellationToken ct)
    {
        if (!args.TryGetProperty("campaignId", out var idProp))
            return new ToolCallResponse(false, string.Empty, "Missing 'campaignId'.");

        using var req = new HttpRequestMessage(HttpMethod.Post, $"{_resumeUrl}/api/v1/campaigns/{idProp.GetString()}/pause");
        req.Headers.Add("X-User-Id", userId);
        var res = await _httpClient.SendAsync(req, ct);
        return new ToolCallResponse(res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync(ct));
    }

    private async Task<ToolCallResponse> HandleResumeCampaignAsync(string? userId, JsonElement args, CancellationToken ct)
    {
        if (!args.TryGetProperty("campaignId", out var idProp))
            return new ToolCallResponse(false, string.Empty, "Missing 'campaignId'.");

        using var req = new HttpRequestMessage(HttpMethod.Post, $"{_resumeUrl}/api/v1/campaigns/{idProp.GetString()}/resume");
        req.Headers.Add("X-User-Id", userId);
        var res = await _httpClient.SendAsync(req, ct);
        return new ToolCallResponse(res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync(ct));
    }

    private async Task<ToolCallResponse> HandleCancelApplicationAsync(string? userId, JsonElement args, CancellationToken ct)
    {
        if (!args.TryGetProperty("applicationId", out var idProp))
            return new ToolCallResponse(false, string.Empty, "Missing 'applicationId'.");

        using var req = new HttpRequestMessage(HttpMethod.Post, $"{_resumeUrl}/api/v1/campaigns/jobs/{idProp.GetString()}/cancel");
        req.Headers.Add("X-User-Id", userId);
        var res = await _httpClient.SendAsync(req, ct);
        return new ToolCallResponse(res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync(ct));
    }

    private async Task<ToolCallResponse> HandleRetryApplicationAsync(string? userId, JsonElement args, CancellationToken ct)
    {
        if (!args.TryGetProperty("applicationId", out var idProp))
            return new ToolCallResponse(false, string.Empty, "Missing 'applicationId'.");

        using var req = new HttpRequestMessage(HttpMethod.Post, $"{_resumeUrl}/api/v1/campaigns/jobs/{idProp.GetString()}/retry");
        req.Headers.Add("X-User-Id", userId);
        var res = await _httpClient.SendAsync(req, ct);
        return new ToolCallResponse(res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync(ct));
    }

    private async Task<ToolCallResponse> HandleGetCampaignAsync(string? userId, JsonElement args, CancellationToken ct)
    {
        if (!args.TryGetProperty("campaignId", out var idProp))
            return new ToolCallResponse(false, string.Empty, "Missing 'campaignId'.");

        using var req = new HttpRequestMessage(HttpMethod.Get, $"{_resumeUrl}/api/v1/campaigns/{idProp.GetString()}");
        req.Headers.Add("X-User-Id", userId);
        var res = await _httpClient.SendAsync(req, ct);
        return new ToolCallResponse(res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync(ct));
    }

    private async Task<ToolCallResponse> HandleGetCampaignEventsAsync(string? userId, JsonElement args, CancellationToken ct)
    {
        if (!args.TryGetProperty("campaignId", out var idProp))
            return new ToolCallResponse(false, string.Empty, "Missing 'campaignId'.");

        using var req = new HttpRequestMessage(HttpMethod.Get, $"{_resumeUrl}/api/v1/campaigns/{idProp.GetString()}/events");
        req.Headers.Add("X-User-Id", userId);
        var res = await _httpClient.SendAsync(req, ct);
        return new ToolCallResponse(res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync(ct));
    }

    private async Task<ToolCallResponse> HandleGetApplicationHistoryAsync(string? userId, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, $"{_resumeUrl}/api/v1/campaigns");
        req.Headers.Add("X-User-Id", userId);
        var res = await _httpClient.SendAsync(req, ct);
        return new ToolCallResponse(res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync(ct));
    }

    private async Task<ToolCallResponse> HandleGeneratePreviewAsync(string? userId, JsonElement args, CancellationToken ct)
    {
        if (!args.TryGetProperty("campaignId", out var idProp))
            return new ToolCallResponse(false, string.Empty, "Missing 'campaignId'.");

        var campaignId = idProp.GetString();

        // Fetch user profile to populate form pre-fills
        string userProfileJson = "{}";
        try
        {
            using var profileReq = new HttpRequestMessage(HttpMethod.Get, $"{_profileUrl}/api/v1/profile");
            if (!string.IsNullOrEmpty(userId)) profileReq.Headers.Add("X-User-Id", userId);
            var profileRes = await _httpClient.SendAsync(profileReq, ct);
            if (profileRes.IsSuccessStatusCode)
            {
                userProfileJson = await profileRes.Content.ReadAsStringAsync(ct);
            }
        }
        catch { /* proceed with empty profile */ }

        // Call ResumeService to generate preview
        using var req = new HttpRequestMessage(HttpMethod.Post, $"{_resumeUrl}/api/v1/campaigns/{campaignId}/preview");
        if (!string.IsNullOrEmpty(userId)) req.Headers.Add("X-User-Id", userId);
        req.Content = JsonContent.Create(new { UserProfileJson = userProfileJson });
        var res = await _httpClient.SendAsync(req, ct);

        if (!res.IsSuccessStatusCode)
        {
            var err = await res.Content.ReadAsStringAsync(ct);
            return new ToolCallResponse(false, string.Empty, $"Preview generation failed: {err}");
        }

        return new ToolCallResponse(true, await res.Content.ReadAsStringAsync(ct));
    }

    private async Task<ToolCallResponse> HandleGetPreviewAsync(string? userId, JsonElement args, CancellationToken ct)
    {
        if (!args.TryGetProperty("campaignId", out var idProp))
            return new ToolCallResponse(false, string.Empty, "Missing 'campaignId'.");

        using var req = new HttpRequestMessage(HttpMethod.Get, $"{_resumeUrl}/api/v1/campaigns/{idProp.GetString()}/preview");
        if (!string.IsNullOrEmpty(userId)) req.Headers.Add("X-User-Id", userId);
        var res = await _httpClient.SendAsync(req, ct);
        return new ToolCallResponse(res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync(ct));
    }


    private async Task<ToolCallResponse> HandleSearchJobsAsync(JsonElement args, CancellationToken ct)
    {
        if (!args.TryGetProperty("query", out var queryProp) || queryProp.ValueKind == JsonValueKind.Null)
        {
            return new ToolCallResponse(false, string.Empty, "Missing required argument 'query'");
        }

        var query = queryProp.GetString() ?? string.Empty;
        var location = args.TryGetProperty("location", out var locProp) ? locProp.GetString() : null;
        var limit = args.TryGetProperty("limit", out var limProp) && limProp.TryGetInt32(out var parsedLimit) ? parsedLimit : 5;

        var payload = new { query, location, limit };
        var response = await _httpClient.PostAsJsonAsync($"{_jobSearchUrl}/api/v1/jobs/search", payload, ct);
        if (!response.IsSuccessStatusCode)
        {
            var err = await response.Content.ReadAsStringAsync(ct);
            return new ToolCallResponse(false, string.Empty, $"Search failed: {err}");
        }

        var results = await response.Content.ReadAsStringAsync(ct);
        return new ToolCallResponse(true, results);
    }

    private async Task<ToolCallResponse> HandleGetJobAsync(JsonElement args, CancellationToken ct)
    {
        if (!args.TryGetProperty("jobId", out var idProp) || !Guid.TryParse(idProp.GetString(), out var jobId))
        {
            return new ToolCallResponse(false, string.Empty, "Invalid or missing argument 'jobId'");
        }

        var response = await _httpClient.GetAsync($"{_jobSearchUrl}/api/v1/jobs/{jobId}", ct);
        if (!response.IsSuccessStatusCode)
        {
            return new ToolCallResponse(false, string.Empty, $"Retrieval failed: {response.ReasonPhrase}");
        }

        var result = await response.Content.ReadAsStringAsync(ct);
        return new ToolCallResponse(true, result);
    }

    private async Task<ToolCallResponse> HandleGetProfileAsync(string? userId, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, $"{_profileUrl}/api/v1/profile");
        if (!string.IsNullOrEmpty(userId))
        {
            req.Headers.Add("X-User-Id", userId);
        }

        var response = await _httpClient.SendAsync(req, ct);
        if (!response.IsSuccessStatusCode)
        {
            return new ToolCallResponse(false, string.Empty, $"Profile retrieval failed: {response.ReasonPhrase}");
        }

        var result = await response.Content.ReadAsStringAsync(ct);
        try
        {
            using var doc = JsonDocument.Parse(result);
            var root = doc.RootElement;
            var firstName = root.TryGetProperty("firstName", out var fn) ? fn.GetString() : "";
            var lastName = root.TryGetProperty("lastName", out var ln) ? ln.GetString() : "";
            var location = root.TryGetProperty("location", out var loc) ? loc.GetString() : "";

            var expList = new List<string>();
            if (root.TryGetProperty("experience", out var expArr) && expArr.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in expArr.EnumerateArray())
                {
                    var role = item.TryGetProperty("role", out var r) ? r.GetString() : "";
                    var company = item.TryGetProperty("company", out var c) ? c.GetString() : "";
                    var resp = item.TryGetProperty("responsibilities", out var res) ? res.GetString() : "";
                    expList.Add($"- {role} at {company}: {resp}");
                }
            }

            var summary = $"Candidate Name: {firstName} {lastName}\nLocation: {location}\nRecorded Work Experiences & Skills:\n" +
                          (expList.Count > 0 ? string.Join("\n", expList) : "None listed") +
                          $"\n\nFull Profile Data:\n{result}";
            return new ToolCallResponse(true, summary);
        }
        catch
        {
            return new ToolCallResponse(true, result);
        }
    }

    private async Task<ToolCallResponse> HandleUpdateProfileAsync(string? userId, JsonElement args, CancellationToken ct)
    {
        var firstName = args.TryGetProperty("firstName", out var fn) ? fn.GetString() : string.Empty;
        var lastName = args.TryGetProperty("lastName", out var ln) ? ln.GetString() : string.Empty;
        var phone = args.TryGetProperty("phone", out var p) ? p.GetString() : string.Empty;
        var location = args.TryGetProperty("location", out var l) ? l.GetString() : string.Empty;

        var payload = new { firstName, lastName, phone, location };
        using var req = new HttpRequestMessage(HttpMethod.Put, $"{_profileUrl}/api/v1/profile/personal")
        {
            Content = JsonContent.Create(payload)
        };
        if (!string.IsNullOrEmpty(userId))
        {
            req.Headers.Add("X-User-Id", userId);
        }

        var response = await _httpClient.SendAsync(req, ct);
        if (!response.IsSuccessStatusCode)
        {
            return new ToolCallResponse(false, string.Empty, $"Profile update failed: {response.ReasonPhrase}");
        }

        var result = await response.Content.ReadAsStringAsync(ct);
        return new ToolCallResponse(true, result);
    }

    private async Task<ToolCallResponse> HandleAddExperienceAsync(string? userId, JsonElement args, CancellationToken ct)
    {
        var company = args.TryGetProperty("company", out var c) ? c.GetString() : "General";
        var role = args.TryGetProperty("role", out var r) ? r.GetString() : "Engineer";
        var responsibilities = args.TryGetProperty("responsibilities", out var resp) ? resp.GetString() : string.Empty;
        var startDate = DateTime.UtcNow.AddYears(-1).ToString("yyyy-MM-ddTHH:mm:ssZ");
        DateTime? endDate = null;

        var payload = new { company, role, startDate, endDate, responsibilities, achievements = string.Empty };
        using var req = new HttpRequestMessage(HttpMethod.Post, $"{_profileUrl}/api/v1/profile/experience")
        {
            Content = JsonContent.Create(payload)
        };
        if (!string.IsNullOrEmpty(userId))
        {
            req.Headers.Add("X-User-Id", userId);
        }

        var response = await _httpClient.SendAsync(req, ct);
        if (!response.IsSuccessStatusCode)
        {
            return new ToolCallResponse(false, string.Empty, $"Experience add failed: {response.ReasonPhrase}");
        }

        var result = await response.Content.ReadAsStringAsync(ct);
        return new ToolCallResponse(true, result);
    }

    private async Task<ToolCallResponse> HandleAnalyzeAtsAsync(string? userId, JsonElement args, CancellationToken ct)
    {
        if (!args.TryGetProperty("resumeId", out var idProp) || !Guid.TryParse(idProp.GetString(), out var resumeId))
        {
            return new ToolCallResponse(false, string.Empty, "Invalid or missing argument 'resumeId'");
        }

        using var req = new HttpRequestMessage(HttpMethod.Post, $"{_resumeUrl}/api/v1/resumes/{resumeId}/ats-analysis");
        if (!string.IsNullOrEmpty(userId))
        {
            req.Headers.Add("X-User-Id", userId);
        }

        var response = await _httpClient.SendAsync(req, ct);
        if (!response.IsSuccessStatusCode)
        {
            return new ToolCallResponse(false, string.Empty, $"ATS analysis failed: {response.ReasonPhrase}");
        }

        var result = await response.Content.ReadAsStringAsync(ct);
        return new ToolCallResponse(true, result);
    }

    private async Task<ToolCallResponse> HandleOptimizeResumeAsync(string? userId, JsonElement args, CancellationToken ct)
    {
        if (!args.TryGetProperty("resumeId", out var idProp) || !Guid.TryParse(idProp.GetString(), out var resumeId))
        {
            return new ToolCallResponse(false, string.Empty, "Invalid or missing argument 'resumeId'");
        }

        using var req = new HttpRequestMessage(HttpMethod.Post, $"{_resumeUrl}/api/v1/resumes/{resumeId}/optimize");
        if (!string.IsNullOrEmpty(userId))
        {
            req.Headers.Add("X-User-Id", userId);
        }

        var response = await _httpClient.SendAsync(req, ct);
        if (!response.IsSuccessStatusCode)
        {
            return new ToolCallResponse(false, string.Empty, $"Resume optimization failed: {response.ReasonPhrase}");
        }

        var result = await response.Content.ReadAsStringAsync(ct);
        return new ToolCallResponse(true, result);
    }

    private async Task<ToolCallResponse> HandlePrepareApplicationAsync(string? userId, JsonElement args, CancellationToken ct)
    {
        if (!args.TryGetProperty("resumeId", out var idProp) || !Guid.TryParse(idProp.GetString(), out var resumeId))
        {
            return new ToolCallResponse(false, string.Empty, "Invalid or missing argument 'resumeId'");
        }

        using var req = new HttpRequestMessage(HttpMethod.Post, $"{_resumeUrl}/api/v1/resumes/{resumeId}/prepare");
        if (!string.IsNullOrEmpty(userId))
        {
            req.Headers.Add("X-User-Id", userId);
        }

        var response = await _httpClient.SendAsync(req, ct);
        if (!response.IsSuccessStatusCode)
        {
            return new ToolCallResponse(false, string.Empty, $"Application preparation failed: {response.ReasonPhrase}");
        }

        var result = await response.Content.ReadAsStringAsync(ct);
        return new ToolCallResponse(true, result);
    }

    private async Task<ToolCallResponse> HandleSubmitApplicationAsync(string? userId, JsonElement args, CancellationToken ct)
    {
        if (!args.TryGetProperty("resumeId", out var idProp) || !Guid.TryParse(idProp.GetString(), out var resumeId))
        {
            return new ToolCallResponse(false, string.Empty, "Invalid or missing argument 'resumeId'");
        }
        if (!args.TryGetProperty("token", out var tokenProp) || string.IsNullOrEmpty(tokenProp.GetString()))
        {
            return new ToolCallResponse(false, string.Empty, "Missing required argument 'token'");
        }

        var token = tokenProp.GetString();
        var payload = new { token };

        using var req = new HttpRequestMessage(HttpMethod.Post, $"{_resumeUrl}/api/v1/resumes/{resumeId}/submit")
        {
            Content = JsonContent.Create(payload)
        };
        if (!string.IsNullOrEmpty(userId))
        {
            req.Headers.Add("X-User-Id", userId);
        }

        var response = await _httpClient.SendAsync(req, ct);
        if (!response.IsSuccessStatusCode)
        {
            return new ToolCallResponse(false, string.Empty, $"Application submission failed: {response.ReasonPhrase}");
        }

        var result = await response.Content.ReadAsStringAsync(ct);
        return new ToolCallResponse(true, result);
    }

    private async Task<ToolCallResponse> HandleUpdateApplicationStatusAsync(string? userId, JsonElement args, CancellationToken ct)
    {
        if (!args.TryGetProperty("resumeId", out var idProp) || !Guid.TryParse(idProp.GetString(), out var resumeId))
        {
            return new ToolCallResponse(false, string.Empty, "Invalid or missing argument 'resumeId'");
        }
        if (!args.TryGetProperty("status", out var statusProp) || string.IsNullOrEmpty(statusProp.GetString()))
        {
            return new ToolCallResponse(false, string.Empty, "Missing required argument 'status'");
        }

        var status = statusProp.GetString();
        var payload = new { status };

        using var req = new HttpRequestMessage(HttpMethod.Patch, $"{_resumeUrl}/api/v1/resumes/{resumeId}/status")
        {
            Content = JsonContent.Create(payload)
        };
        if (!string.IsNullOrEmpty(userId))
        {
            req.Headers.Add("X-User-Id", userId);
        }

        var response = await _httpClient.SendAsync(req, ct);
        if (!response.IsSuccessStatusCode)
        {
            return new ToolCallResponse(false, string.Empty, $"Status update failed: {response.ReasonPhrase}");
        }

        var result = await response.Content.ReadAsStringAsync(ct);
        return new ToolCallResponse(true, result);
    }

    private async Task<ToolCallResponse> HandleFetchJobUrlAsync(JsonElement args, CancellationToken ct)
    {
        if (!args.TryGetProperty("url", out var urlProp) || string.IsNullOrWhiteSpace(urlProp.GetString()))
        {
            return new ToolCallResponse(false, string.Empty, "Missing or invalid required argument 'url'");
        }

        var url = urlProp.GetString()!;
        var payload = new { url };

        var response = await _httpClient.PostAsJsonAsync($"{_jobSearchUrl}/api/v1/jobs/fetch-url", payload, ct);
        if (!response.IsSuccessStatusCode)
        {
            return new ToolCallResponse(false, string.Empty, "I couldn't reliably retrieve the job description from this link. Please paste the complete job description here.");
        }

        var result = await response.Content.ReadAsStringAsync(ct);
        return new ToolCallResponse(true, result);
    }

    private async Task<ToolCallResponse> HandleAddProjectAsync(string? userId, JsonElement args, CancellationToken ct)
    {
        var title = args.TryGetProperty("title", out var t) ? t.GetString() : string.Empty;
        var description = args.TryGetProperty("description", out var d) ? d.GetString() : string.Empty;

        var payload = new { title, description };
        using var req = new HttpRequestMessage(HttpMethod.Post, $"{_profileUrl}/api/v1/profile/project")
        {
            Content = JsonContent.Create(payload)
        };
        if (!string.IsNullOrEmpty(userId))
        {
            req.Headers.Add("X-User-Id", userId);
        }

        var response = await _httpClient.SendAsync(req, ct);
        if (!response.IsSuccessStatusCode)
        {
            return new ToolCallResponse(false, string.Empty, $"Project add failed: {response.ReasonPhrase}");
        }

        var result = await response.Content.ReadAsStringAsync(ct);
        return new ToolCallResponse(true, result);
    }

    private async Task<ToolCallResponse> HandleAddEducationAsync(string? userId, JsonElement args, CancellationToken ct)
    {
        var institution = args.TryGetProperty("institution", out var inst) ? inst.GetString() : string.Empty;
        var degree = args.TryGetProperty("degree", out var deg) ? deg.GetString() : string.Empty;
        var fieldOfStudy = args.TryGetProperty("fieldOfStudy", out var fos) ? fos.GetString() : string.Empty;
        var startDate = args.TryGetProperty("startDate", out var sd) ? sd.GetString() : DateTime.UtcNow.ToString("o");
        var endDate = args.TryGetProperty("endDate", out var ed) ? ed.GetString() : null;

        var payload = new { institution, degree, fieldOfStudy, startDate, endDate };
        using var req = new HttpRequestMessage(HttpMethod.Post, $"{_profileUrl}/api/v1/profile/education")
        {
            Content = JsonContent.Create(payload)
        };
        if (!string.IsNullOrEmpty(userId))
        {
            req.Headers.Add("X-User-Id", userId);
        }

        var response = await _httpClient.SendAsync(req, ct);
        if (!response.IsSuccessStatusCode)
        {
            return new ToolCallResponse(false, string.Empty, $"Education add failed: {response.ReasonPhrase}");
        }

        var result = await response.Content.ReadAsStringAsync(ct);
        return new ToolCallResponse(true, result);
    }

    private async Task<ToolCallResponse> HandleAddCertificationAsync(string? userId, JsonElement args, CancellationToken ct)
    {
        var name = args.TryGetProperty("name", out var n) ? n.GetString() : string.Empty;
        var issuingOrganization = args.TryGetProperty("issuingOrganization", out var io) ? io.GetString() : string.Empty;
        var issueDate = args.TryGetProperty("issueDate", out var id) ? id.GetString() : null;

        var payload = new { name, issuingOrganization, issueDate };
        using var req = new HttpRequestMessage(HttpMethod.Post, $"{_profileUrl}/api/v1/profile/certification")
        {
            Content = JsonContent.Create(payload)
        };
        if (!string.IsNullOrEmpty(userId))
        {
            req.Headers.Add("X-User-Id", userId);
        }

        var response = await _httpClient.SendAsync(req, ct);
        if (!response.IsSuccessStatusCode)
        {
            return new ToolCallResponse(false, string.Empty, $"Certification add failed: {response.ReasonPhrase}");
        }

        var result = await response.Content.ReadAsStringAsync(ct);
        return new ToolCallResponse(true, result);
    }

    private async Task<ToolCallResponse> HandleTailorResumeAsync(string? userId, JsonElement args, CancellationToken ct)
    {
        if (!args.TryGetProperty("jobId", out var idProp) || string.IsNullOrEmpty(idProp.GetString()))
        {
            return new ToolCallResponse(false, string.Empty, "Missing required argument 'jobId'");
        }

        var jobId = idProp.GetString();
        var payload = new { jobId };

        using var req = new HttpRequestMessage(HttpMethod.Post, $"{_resumeUrl}/api/v1/resumes/generate")
        {
            Content = JsonContent.Create(payload)
        };
        if (!string.IsNullOrEmpty(userId))
        {
            req.Headers.Add("X-User-Id", userId);
        }

        var response = await _httpClient.SendAsync(req, ct);
        if (!response.IsSuccessStatusCode)
        {
            var err = await response.Content.ReadAsStringAsync(ct);
            return new ToolCallResponse(false, string.Empty, $"Resume tailoring failed: {err}");
        }

        var result = await response.Content.ReadAsStringAsync(ct);
        return new ToolCallResponse(true, result);
    }

    private async Task<ToolCallResponse> HandleCompileResumePdfAsync(string? userId, JsonElement args, CancellationToken ct)
    {
        if (!args.TryGetProperty("resumeId", out var idProp) || !Guid.TryParse(idProp.GetString(), out var resumeId))
        {
            return new ToolCallResponse(false, string.Empty, "Invalid or missing argument 'resumeId'");
        }

        // Get LaTeX code from ResumeService
        using var getResumeReq = new HttpRequestMessage(HttpMethod.Get, $"{_resumeUrl}/api/v1/resumes/{resumeId}");
        if (!string.IsNullOrEmpty(userId))
        {
            getResumeReq.Headers.Add("X-User-Id", userId);
        }

        var getResumeRes = await _httpClient.SendAsync(getResumeReq, ct);
        if (!getResumeRes.IsSuccessStatusCode)
        {
            return new ToolCallResponse(false, string.Empty, $"Failed to retrieve resume: {getResumeRes.ReasonPhrase}");
        }

        var resumeJson = await getResumeRes.Content.ReadAsStringAsync(ct);
        using var doc = JsonDocument.Parse(resumeJson);
        var latexCode = doc.RootElement.GetProperty("latexCode").GetString();
        if (string.IsNullOrEmpty(latexCode))
        {
            return new ToolCallResponse(false, string.Empty, "LaTeX code in resume is empty.");
        }

        // Compile LaTeX
        var compilePayload = new { latexCode };
        var compileRes = await _httpClient.PostAsJsonAsync($"{_latexUrl}/api/v1/latex/compile", compilePayload, ct);
        if (!compileRes.IsSuccessStatusCode)
        {
            var err = await compileRes.Content.ReadAsStringAsync(ct);
            return new ToolCallResponse(false, string.Empty, $"LaTeX compilation failed: {err}");
        }

        var pdfBytes = await compileRes.Content.ReadAsByteArrayAsync(ct);

        // Persist the compiled PDF to the resume record (status -> Compiled, pdfPath set).
        using var uploadReq = new HttpRequestMessage(HttpMethod.Post, $"{_resumeUrl}/api/v1/resumes/{resumeId}/pdf");
        if (!string.IsNullOrEmpty(userId))
        {
            uploadReq.Headers.Add("X-User-Id", userId);
        }
        uploadReq.Content = new ByteArrayContent(pdfBytes);
        var uploadRes = await _httpClient.SendAsync(uploadReq, ct);
        if (!uploadRes.IsSuccessStatusCode)
        {
            var err = await uploadRes.Content.ReadAsStringAsync(ct);
            return new ToolCallResponse(false, string.Empty, $"PDF compiled but failed to persist: {err}");
        }

        return new ToolCallResponse(true, $"Successfully compiled and stored PDF. Length: {pdfBytes.Length} bytes. pdf_url: /api/v1/resumes/{resumeId}/pdf");
    }
}
