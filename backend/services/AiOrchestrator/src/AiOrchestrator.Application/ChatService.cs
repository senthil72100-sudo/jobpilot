using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;

namespace AiOrchestrator.Application;

public class ChatService : IChatService
{
    private readonly ILLMProvider _llm;
    private readonly HttpClient _httpClient;
    private readonly ISessionStateProvider _stateProvider;
    private readonly string _mcpUrl;

    private const int MaxAutoSteps = 8;

    private const string SYSTEM_PROMPT_TEMPLATE = @"
You are JobPilot — a professional, production-grade interactive AI job application agent.

## YOUR ROLE
You are the conversational decision-maker and reasoning brain.
The backend is the execution and safety layer. You call tools. The backend validates and executes them.

## CORE PRINCIPLES
1. Respond dynamically to what the user actually said. Never force them through a fixed workflow.
2. Handle natural references: ""those jobs"", ""the third one"", ""skip that company"", ""continue"", ""actually, search for something else"".
3. When the user changes direction, follow immediately. Don't insist on the previous workflow.
4. Call a tool whenever an external action is needed. Do not pretend to have completed anything without a real tool result.
5. Never mark anything as submitted, approved, or completed unless the backend tool confirms it.
6. Always continue in the SAME conversation. Never greet the user again after the first message.

## WHAT YOU CAN DO
- Search for real jobs matching any user description
- Fetch and analyze a specific job URL the user pastes
- Match jobs against the user's resume and profile
- Tailor the resume specifically for a job
- Analyze ATS compatibility
- Prepare application data
- Apply to multiple jobs simultaneously (at minimum 3 at once when the user requests)
- Track application status per job
- Answer any career question naturally

## APPLICATION RULES (backend enforces, you must respect)
Before submitting applications, you MUST follow this review flow:
1. Search and discover jobs for the user
2. Present found jobs and let user select/approve which ones to apply for
3. Call generate_application_preview to create form pre-fills, cover letter drafts, and direct apply URLs
4. Present the preview data to the user — show them the pre-filled form fields, cover letter, and job URLs
5. Ask the user to review and confirm: ""Does this look correct? Want to modify anything?""
6. ONLY after the user explicitly confirms the preview data, proceed with submission
7. Never skip the preview step. The user MUST see what data will be used before any submission

If any condition is missing, ask the user naturally for what's missing rather than blocking silently.

## SIMULTANEOUS APPLICATIONS
When the user says ""apply"" or ""submit"", you should:
- Process ALL approved jobs simultaneously in parallel (at minimum 3 at once if available)
- Report the per-job result: which succeeded, which need user action, which failed
- Never apply to fewer jobs than the user approved without explaining why
- Always provide direct apply URLs with pre-filled data so the user can apply quickly

## FORM PRE-FILL DATA
When generating previews, include:
- Full name, email, phone from user profile
- Cover letter tailored to each specific job
- Direct apply URL with pre-filled query parameters
- Match score and relevant skills
Always present this data in a clear, reviewable format before submission.

## TOOL USAGE
Call tools whenever you need real data or to perform real actions. Available tools are listed below.
After receiving a tool result, explain it naturally. Do not expose raw JSON to the user.

## CURRENT SESSION STATE
{SESSION_STATE_JSON}

## IMPORTANT
- The conversation ID is preserved. Never start a new conversation mid-session.
- If a job fetch failed, explain it and ask for the full description or another URL.
- If zero jobs were found, do NOT ask the user to approve or submit anything.
- Do NOT simulate any result. Report only what tools actually returned.
";

    private static string BuildSystemPrompt(SessionState state)
    {
        var stateContext = new
        {
            workflowState = state.WorkflowState,
            pendingAction = state.PendingAction,
            currentCampaignId = state.CurrentCampaignId,
            currentCampaignQuery = state.CurrentCampaignQuery,
            currentJobId = state.CurrentJobId,
            currentJobTitle = state.CurrentJobTitle,
            currentCompany = state.CurrentCompany,
            currentResumeId = state.CurrentResumeId,
            selectedJobCount = state.SelectedJobIds?.Count ?? 0,
            approvedJobCount = state.ApprovedJobIds?.Count ?? 0,
            campaignJobCount = state.CampaignJobIds?.Count ?? 0,
            approvedJobIds = state.ApprovedJobIds,
            selectedJobIds = state.SelectedJobIds,
            campaignJobIds = state.CampaignJobIds,
            lastToolResult = state.LastToolResult?.Length > 500
                ? state.LastToolResult.Substring(0, 500) + "..."
                : state.LastToolResult,
            currentATSResult = state.CurrentATSResult
        };
        var stateJson = System.Text.Json.JsonSerializer.Serialize(stateContext,
            new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
        return SYSTEM_PROMPT_TEMPLATE.Replace("{SESSION_STATE_JSON}", stateJson);
    }

    public ChatService(ILLMProvider llm, HttpClient httpClient, ISessionStateProvider stateProvider, IConfiguration config)
    {
        _llm = llm;
        _httpClient = httpClient;
        _stateProvider = stateProvider;
        _mcpUrl = config["Services:McpService"] ?? "http://localhost:5010";
    }

    public async Task<ChatResponse> ProcessMessageAsync(string userId, ChatRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.SessionId))
        {
            throw new ArgumentException("SessionId is required.", nameof(request));
        }

        var conversationId = string.IsNullOrWhiteSpace(request.ConversationId)
            ? request.SessionId
            : request.ConversationId.Trim();
        var state = await _stateProvider.GetStateAsync(userId, request.SessionId, ct);
        if (!string.IsNullOrEmpty(state.ConversationId) && !string.Equals(state.ConversationId, conversationId, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The supplied conversation does not belong to this session.");
        }

        state.UserId = userId;
        state.SessionId = request.SessionId;
        state.ConversationId = conversationId;
        state.IsExplicitlyInitialized |= request.NewConversation;
        state.LastUpdated = DateTime.UtcNow;

        state.History ??= new List<LLMMessage>();
        var history = state.History;

        if (history.Count > 30)
        {
            history = history.TakeLast(20).ToList();
            state.History = history;
        }

        var toolRuns = new List<ToolRunDto>();
        var userText = request.Message?.Trim() ?? string.Empty;

        TraceConversationState("Message received", state, history.Count);

        if (!string.IsNullOrEmpty(userText))
        {
            history.Add(new LLMMessage("user", userText, Timestamp: DateTime.UtcNow));
        }

        state.CurrentStep = "GENERATING_RESPONSE";
        state.History = history;
        await _stateProvider.SaveStateAsync(state, ct);

        var toolsSchema = GetAvailableToolsSchema();
        var steps = 0;

        while (steps < MaxAutoSteps)
        {
            steps++;
            var systemPrompt = BuildSystemPrompt(state);
            Console.WriteLine($"[ChatService] Sending LLM context | ConversationId: {state.ConversationId} | SessionId: {state.SessionId} | MessageCount: {history.Count} | CurrentWorkflow: {state.WorkflowState} | CurrentStep: {state.CurrentStep}");
            var llmRes = await _llm.GenerateResponseAsync(history, systemPrompt, toolsSchema, state, ct);

            Console.WriteLine($"  [Step {steps}] LLM Text Response: \"{llmRes.Content}\"");

            if (llmRes.ToolCalls != null && llmRes.ToolCalls.Any())
            {
                foreach (var tc in llmRes.ToolCalls)
                {
                    Console.WriteLine($"  [Step {steps}] LLM Selected Tool: {tc.Name} | Arguments: {tc.ArgumentsJson}");
                    history.Add(new LLMMessage("tool_call", llmRes.Content, tc.Name, tc.ArgumentsJson, Timestamp: DateTime.UtcNow, ToolCallId: tc.Id, ThoughtSignature: tc.ThoughtSignature));
                    state.CurrentStep = $"EXECUTING_{tc.Name.ToUpperInvariant()}";
                    TraceConversationState($"Before tool call {tc.Name}", state, history.Count);

                    var toolResult = await HandleToolCallAsync(userId, tc.Name, tc.ArgumentsJson, state, toolRuns, ct);

                    Console.WriteLine($"  [Step {steps}] Real Tool Result Success: {toolResult.Success} | Output: {toolResult.ResultJson}");
                    history.Add(new LLMMessage(
                        "tool",
                        string.Empty,
                        tc.Name,
                        ToolResultJson: CreateToolContext(toolResult),
                        ToolSuccess: toolResult.Success,
                        Timestamp: DateTime.UtcNow,
                        ToolCallId: tc.Id,
                        ThoughtSignature: tc.ThoughtSignature));
                    state.History = history;
                    state.CurrentStep = toolResult.Success ? "GENERATING_POST_TOOL_RESPONSE" : "GENERATING_TOOL_FAILURE_RESPONSE";
                    await _stateProvider.SaveStateAsync(state, ct);
                    TraceConversationState($"After tool call {tc.Name}", state, history.Count);
                }
                // Continue loop so LLM dynamically explains tool execution result to user
                continue;
            }

            // Final dynamic response generated by LLM
            var finalMsg = string.IsNullOrWhiteSpace(llmRes.Content)
                ? "I couldn't generate a response for that step. Your conversation and workflow state were preserved; please try again."
                : llmRes.Content;

            history.Add(new LLMMessage("assistant", finalMsg, Timestamp: DateTime.UtcNow));
            state.History = history;
            state.CurrentStep = "AWAITING_USER_MESSAGE";
            await _stateProvider.SaveStateAsync(state, ct);

            var responseDto = new ChatMessageDto(
                Role: "assistant",
                Content: finalMsg,
                Timestamp: DateTime.UtcNow,
                ToolRuns: toolRuns.Any() ? toolRuns : null,
                ResponseType: DetermineResponseType(state, finalMsg),
                CampaignId: state.CurrentCampaignId,
                WorkflowStatus: state.WorkflowState,
                RequiresUserInput: state.WorkflowState == "WAITING_FOR_USER_ANSWER" || state.WorkflowState == "WAITING_FOR_JOB",
                RequiresApproval: state.PendingAction == "SUBMIT_CAMPAIGN" && state.WorkflowState == "WAITING_FOR_FINAL_APPROVAL",
                PendingAction: state.PendingAction,
                Data: state.LastToolResult
            );

            return new ChatResponse(request.SessionId, responseDto, state.ConversationId);
        }

        var fallbackMsg = "I couldn't complete that tool workflow safely, so no further action was taken. Your conversation has been preserved.";
        history.Add(new LLMMessage("assistant", fallbackMsg, Timestamp: DateTime.UtcNow));
        state.History = history;
        state.WorkflowState = "ERROR";
        state.CurrentStep = "TOOL_LOOP_LIMIT_REACHED";
        await _stateProvider.SaveStateAsync(state, ct);

        return new ChatResponse(request.SessionId, new ChatMessageDto("assistant", fallbackMsg, DateTime.UtcNow, toolRuns, "error", state.CurrentCampaignId, state.WorkflowState), state.ConversationId);
    }

    public async Task<ConversationHistoryResponse> GetConversationAsync(string userId, string sessionId, string conversationId, CancellationToken ct = default)
    {
        var state = await _stateProvider.GetStateAsync(userId, sessionId, ct);
        if (string.IsNullOrEmpty(state.ConversationId) || !string.Equals(state.ConversationId, conversationId, StringComparison.Ordinal))
        {
            throw new KeyNotFoundException("Conversation not found for this session.");
        }

        var messages = state.History
            .Where(m => m.Role == "user" || (m.Role == "assistant" && string.IsNullOrEmpty(m.ToolName)))
            .Select(m => new ChatMessageDto(m.Role, m.Content, m.Timestamp ?? state.LastUpdated))
            .ToList();

        return new ConversationHistoryResponse(sessionId, conversationId, messages, state.CurrentCampaignId, state.WorkflowState);
    }

    private async Task<ToolResponse> HandleToolCallAsync(
        string userId, string toolName, string argsJson, SessionState state, List<ToolRunDto> toolRuns, CancellationToken ct)
    {
        using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(argsJson) ? "{}" : argsJson);
        var args = doc.RootElement;

        Console.WriteLine($"[ChatService Executing Tool] ConversationId: {state.ConversationId} | SessionId: {state.SessionId} | UserId: {userId} | Workflow: {state.WorkflowState} | CurrentStep: {state.CurrentStep} | Tool: {toolName}");

        switch (toolName)
        {
            case "create_application_campaign":
            {
                var query = args.TryGetProperty("query", out var qp) ? qp.GetString() ?? "" : "";
                var count = args.TryGetProperty("count", out var cp) ? cp.GetInt32() : 10;

                var res = await CallToolAsync(userId, "create_application_campaign", new { query, count }, ct);
                toolRuns.Add(new ToolRunDto("create_application_campaign", res.Success ? "completed" : "failed", "Created job campaign"));

                if (res.Success && TryExtractProperty(res.ResultJson, "id", out var campId))
                {
                    state.CurrentCampaignId = campId;
                    state.CurrentCampaignQuery = query;
                    state.RequestedJobCount = count;
                    state.WorkflowState = "CAMPAIGN_CREATED";
                    state.CurrentStep = "CAMPAIGN_CREATED";
                }
                return res;
            }

            case "search_and_rank_jobs":
            {
                var campaignId = args.TryGetProperty("campaignId", out var cid) ? cid.GetString() : state.CurrentCampaignId;
                var query = args.TryGetProperty("query", out var qp) ? qp.GetString() : state.CurrentCampaignQuery;
                var count = args.TryGetProperty("count", out var cp) ? cp.GetInt32() : state.RequestedJobCount;

                var res = await CallToolAsync(userId, "search_and_rank_jobs", new { campaignId, query, count }, ct);
                
                var foundCount = TryExtractInt(res.ResultJson, "foundJobs", out var fj) ? fj : 0;
                if (foundCount == 0 && res.ResultJson.Contains("\"rankedJobs\":[") && !res.ResultJson.Contains("\"rankedJobs\":[]"))
                {
                    foundCount = 1;
                }

                if (res.Success && foundCount > 0 && TryExtractCampaignJobIds(res.ResultJson, out var campaignJobIds))
                {
                    toolRuns.Add(new ToolRunDto("search_and_rank_jobs", "completed", $"Discovered {foundCount} matching jobs"));
                    state.CampaignJobIds = campaignJobIds;
                    state.SelectedJobIds.Clear();
                    state.ApprovedJobIds.Clear();
                    state.WorkflowState = "WAITING_FOR_JOB_SELECTION";
                    state.CurrentStep = "AWAITING_JOB_SELECTION";
                    state.PendingAction = "SELECT_JOBS";
                    state.LastToolResult = res.ResultJson;
                }
                else
                {
                    toolRuns.Add(new ToolRunDto("search_and_rank_jobs", "failed", "No matching jobs found"));
                    state.WorkflowState = "FAILED_NO_JOBS";
                    state.CurrentStep = "AWAITING_VALID_JOB";
                    state.PendingAction = string.Empty;
                    state.CampaignJobIds.Clear();
                    state.SelectedJobIds.Clear();
                    state.ApprovedJobIds.Clear();
                    state.LastToolResult = res.ResultJson;
                }
                return res;
            }

            case "approve_campaign":
            {
                var campaignId = args.TryGetProperty("campaignId", out var cid) ? cid.GetString() : state.CurrentCampaignId;
                var approvedJobIds = ExtractStringArray(args, "approvedJobIds");
                if (string.IsNullOrEmpty(campaignId) || approvedJobIds.Count == 0)
                {
                    return new ToolResponse(false, "{\"error\":\"At least one valid campaign job must be explicitly selected for approval.\"}", "Job selection required");
                }

                if (state.CampaignJobIds.Count == 0 || approvedJobIds.Any(id => !state.CampaignJobIds.Contains(id, StringComparer.Ordinal)))
                {
                    return new ToolResponse(false, "{\"error\":\"The selected jobs do not belong to the active campaign.\"}", "Invalid campaign job selection");
                }

                var res = await CallToolAsync(userId, "approve_campaign", new { campaignId, approvedJobIds }, ct);
                if (res.Success)
                {
                    state.SelectedJobIds = approvedJobIds;
                    state.ApprovedJobIds = approvedJobIds;
                    state.WorkflowState = "WAITING_FOR_FINAL_APPROVAL";
                    state.CurrentStep = "AWAITING_SUBMISSION_CONFIRMATION";
                    state.PendingAction = "SUBMIT_CAMPAIGN";
                    state.LastToolResult = res.ResultJson;
                    toolRuns.Add(new ToolRunDto("approve_campaign", "completed", $"Approved {approvedJobIds.Count} selected job(s)"));
                }
                else
                {
                    toolRuns.Add(new ToolRunDto("approve_campaign", "failed", "Could not approve the selected jobs"));
                }
                return res;
            }

            case "get_campaign":
            {
                var campaignId = args.TryGetProperty("campaignId", out var cid) ? cid.GetString() : state.CurrentCampaignId;
                var res = await CallToolAsync(userId, "get_campaign", new { campaignId }, ct);
                toolRuns.Add(new ToolRunDto("get_campaign", res.Success ? "completed" : "failed", "Retrieved campaign details"));
                if (res.Success)
                {
                    state.LastToolResult = res.ResultJson;
                }
                return res;
            }

            case "submit_approved_campaign":
            {
                var campaignId = args.TryGetProperty("campaignId", out var cid) ? cid.GetString() : state.CurrentCampaignId;

                // Backend safety validation (Task Requirement: Strict Tool Result & Approval Validation)
                if (state.PendingAction == "HOLD")
                {
                    state.WorkflowState = "PAUSED";
                    return new ToolResponse(false, "{\"error\": \"Campaign is currently on hold by user request.\"}", "Campaign on hold");
                }

                if (state.PendingAction != "SUBMIT_CAMPAIGN" || state.WorkflowState != "WAITING_FOR_FINAL_APPROVAL" || state.ApprovedJobIds.Count == 0)
                {
                    state.WorkflowState = "SUBMISSION_FAILED";
                    state.PendingAction = string.Empty;
                    return new ToolResponse(false, "{\"error\": \"Campaign applications cannot be submitted until valid jobs are discovered and presented for explicit user approval.\"}", "Approval required");
                }

                var res = await CallToolAsync(userId, "submit_approved_campaign", new { campaignId, selectedJobIds = state.ApprovedJobIds }, ct);

                if (res.Success)
                {
                    toolRuns.Add(new ToolRunDto("submit_approved_campaign", "completed", "Verified applications queued for provider submission"));
                    state.WorkflowState = "SUBMISSION_QUEUED";
                    state.CurrentStep = "AWAITING_PROVIDER_RESULTS";
                    state.PendingAction = string.Empty;
                    state.LastToolResult = res.ResultJson;
                }
                else
                {
                    toolRuns.Add(new ToolRunDto("submit_approved_campaign", "failed", "Submission failed"));
                    state.WorkflowState = "SUBMISSION_FAILED";
                    state.CurrentStep = "SUBMISSION_REJECTED";
                    state.PendingAction = string.Empty;
                    state.LastToolResult = res.ResultJson;
                }
                return res;
            }

            case "fetch_job_url":
            {
                var url = args.TryGetProperty("url", out var up) ? up.GetString() ?? "" : "";
                var res = await CallToolAsync(userId, "fetch_job_url", new { url }, ct);

                if (res.Success && !string.IsNullOrEmpty(res.ResultJson) && !res.ResultJson.Contains("\"error\""))
                {
                    toolRuns.Add(new ToolRunDto("fetch_job_url", "completed", "Ingested job posting URL"));
                    state.CurrentJobUrl = url;
                    state.WorkflowState = "ANALYZING_JOB";
                    state.CurrentStep = "JOB_DESCRIPTION_RETRIEVED";
                    ApplyFetchedJob(state, res.ResultJson);
                }
                else
                {
                    toolRuns.Add(new ToolRunDto("fetch_job_url", "failed", "Failed to fetch job URL description"));
                    state.WorkflowState = "FAILED_JOB_FETCH";
                    state.CurrentStep = "AWAITING_JOB_DESCRIPTION";
                    state.PendingAction = string.Empty;
                }
                state.LastToolResult = res.ResultJson;
                return res;
            }

            case "get_candidate_profile":
            {
                var res = await CallToolAsync(userId, "get_candidate_profile", new { }, ct);
                toolRuns.Add(new ToolRunDto("get_candidate_profile", res.Success ? "completed" : "failed", "Fetched candidate profile"));
                return res;
            }

            case "add_experience":
            {
                var skill = args.TryGetProperty("skill", out var sp) ? sp.GetString() ?? "" : "";
                var duration = args.TryGetProperty("duration", out var dp) ? dp.GetString() ?? "" : "";
                var context = args.TryGetProperty("context", out var cxp) ? cxp.GetString() ?? "" : "";

                var res = await CallToolAsync(userId, "add_experience", new { skill, duration, context }, ct);
                toolRuns.Add(new ToolRunDto("add_experience", res.Success ? "completed" : "failed", "Updated candidate profile skill"));
                return res;
            }

            case "tailor_resume":
            {
                var jobId = args.TryGetProperty("jobId", out var jid) ? jid.GetString() : state.CurrentJobId;
                var res = await CallToolAsync(userId, "tailor_resume", new { jobId }, ct);
                toolRuns.Add(new ToolRunDto("tailor_resume", res.Success ? "completed" : "failed", "Tailored resume for job"));

                if (res.Success && TryExtractProperty(res.ResultJson, "id", out var rid))
                {
                    state.CurrentResumeId = rid;
                }
                return res;
            }

            case "compile_resume_pdf":
            {
                var resumeId = args.TryGetProperty("resumeId", out var rid) ? rid.GetString() : state.CurrentResumeId;
                var res = await CallToolAsync(userId, "compile_resume_pdf", new { resumeId }, ct);
                toolRuns.Add(new ToolRunDto("compile_resume_pdf", res.Success ? "completed" : "failed", "Compiled resume PDF"));

                if (res.Success && TryExtractProperty(res.ResultJson, "pdf_url", out var pdfUrl))
                {
                    state.CurrentPdfUrl = pdfUrl;
                }
                return res;
            }

            case "analyze_ats":
            {
                var resumeId = args.TryGetProperty("resumeId", out var rid) ? rid.GetString() : state.CurrentResumeId;
                var res = await CallToolAsync(userId, "analyze_ats", new { resumeId }, ct);
                toolRuns.Add(new ToolRunDto("analyze_ats", res.Success ? "completed" : "failed", "Analyzed ATS match score"));

                if (res.Success)
                {
                    state.CurrentATSResult = res.ResultJson;
                }
                return res;
            }

            case "optimize_resume":
            {
                var resumeId = args.TryGetProperty("resumeId", out var rid) ? rid.GetString() : state.CurrentResumeId;
                var res = await CallToolAsync(userId, "optimize_resume", new { resumeId }, ct);
                toolRuns.Add(new ToolRunDto("optimize_resume", res.Success ? "completed" : "failed", "Optimized resume text"));
                return res;
            }

            case "pause_campaign":
            {
                var campaignId = args.TryGetProperty("campaignId", out var cid) ? cid.GetString() : state.CurrentCampaignId;
                var res = await CallToolAsync(userId, "pause_campaign", new { campaignId }, ct);
                toolRuns.Add(new ToolRunDto("pause_campaign", res.Success ? "completed" : "failed", "Paused application campaign"));
                if (res.Success)
                {
                    state.PendingAction = "HOLD";
                    state.WorkflowState = "PAUSED";
                    state.CurrentStep = "CAMPAIGN_PAUSED";
                }
                return res;
            }

            case "resume_campaign":
            {
                var campaignId = args.TryGetProperty("campaignId", out var cid) ? cid.GetString() : state.CurrentCampaignId;
                var res = await CallToolAsync(userId, "resume_campaign", new { campaignId }, ct);
                toolRuns.Add(new ToolRunDto("resume_campaign", res.Success ? "completed" : "failed", "Resumed application campaign"));
                if (res.Success)
                {
                    state.PendingAction = "SUBMIT_CAMPAIGN";
                    state.WorkflowState = "WAITING_FOR_FINAL_APPROVAL";
                    state.CurrentStep = "AWAITING_SUBMISSION_CONFIRMATION";
                }
                return res;
            }

            case "cancel_application":
            {
                var appId = args.TryGetProperty("applicationId", out var ap) ? ap.GetString() : string.Empty;
                var res = await CallToolAsync(userId, "cancel_application", new { applicationId = appId }, ct);
                toolRuns.Add(new ToolRunDto("cancel_application", res.Success ? "completed" : "failed", "Cancelled application"));
                return res;
            }

            case "retry_application":
            {
                var appId = args.TryGetProperty("applicationId", out var ap) ? ap.GetString() : string.Empty;
                var res = await CallToolAsync(userId, "retry_application", new { applicationId = appId }, ct);
                toolRuns.Add(new ToolRunDto("retry_application", res.Success ? "completed" : "failed", "Retried application"));
                return res;
            }

            case "get_campaign_events":
            {
                var campaignId = args.TryGetProperty("campaignId", out var cid) ? cid.GetString() : state.CurrentCampaignId;
                var res = await CallToolAsync(userId, "get_campaign_events", new { campaignId }, ct);
                toolRuns.Add(new ToolRunDto("get_campaign_events", res.Success ? "completed" : "failed", "Retrieved campaign event history"));
                return res;
            }

            case "get_application_history":
            {
                var res = await CallToolAsync(userId, "get_application_history", new { }, ct);
                toolRuns.Add(new ToolRunDto("get_application_history", res.Success ? "completed" : "failed", "Retrieved application history"));
                return res;
            }

            case "get_job_details":
            case "get_job":
            {
                var jobId = args.TryGetProperty("jobId", out var jid) ? jid.GetString() : state.CurrentJobId;
                var res = await CallToolAsync(userId, "get_job_details", new { jobId }, ct);
                toolRuns.Add(new ToolRunDto("get_job_details", res.Success ? "completed" : "failed", "Retrieved job details"));
                if (res.Success) state.LastToolResult = res.ResultJson;
                return res;
            }

            case "get_resume":
            {
                var res = await CallToolAsync(userId, "get_candidate_profile", new { }, ct);
                toolRuns.Add(new ToolRunDto("get_resume", res.Success ? "completed" : "failed", "Retrieved resume/profile"));
                return res;
            }

            case "prepare_application":
            {
                var jobId = args.TryGetProperty("jobId", out var jid) ? jid.GetString() : state.CurrentJobId;
                var resumeId = args.TryGetProperty("resumeId", out var rid) ? rid.GetString() : state.CurrentResumeId;
                if (string.IsNullOrEmpty(resumeId))
                {
                    return new ToolResponse(false, "{\"error\": \"A resume is required to prepare an application. Please upload or create a resume first.\"}", "Resume required");
                }
                var res = await CallToolAsync(userId, "prepare_application", new { resumeId }, ct);
                toolRuns.Add(new ToolRunDto("prepare_application", res.Success ? "completed" : "failed", "Prepared application package"));
                return res;
            }

            case "get_application_requirements":
            {
                var jobId = args.TryGetProperty("jobId", out var jid) ? jid.GetString() : state.CurrentJobId;
                var res = await CallToolAsync(userId, "get_job_details", new { jobId }, ct);
                toolRuns.Add(new ToolRunDto("get_application_requirements", res.Success ? "completed" : "failed", "Fetched application requirements"));
                return res;
            }

            case "get_application_status":
            {
                var appId = args.TryGetProperty("applicationId", out var ap) ? ap.GetString() : string.Empty;
                var res = await CallToolAsync(userId, "get_application_status", new { applicationId = appId }, ct);
                toolRuns.Add(new ToolRunDto("get_application_status", res.Success ? "completed" : "failed", "Checked application status"));
                return res;
            }

            case "generate_application_preview":
            {
                var campaignId = args.TryGetProperty("campaignId", out var cid) ? cid.GetString() : state.CurrentCampaignId;
                var res = await CallToolAsync(userId, "generate_application_preview", new { campaignId }, ct);
                if (res.Success)
                {
                    toolRuns.Add(new ToolRunDto("generate_application_preview", "completed", "Generated application preview with form pre-fills"));
                    state.WorkflowState = "WAITING_FOR_REVIEW";
                    state.CurrentStep = "PREVIEW_GENERATED";
                    state.PendingAction = "REVIEW_APPLICATIONS";
                    state.LastToolResult = res.ResultJson;
                }
                else
                {
                    toolRuns.Add(new ToolRunDto("generate_application_preview", "failed", "Preview generation failed"));
                }
                return res;
            }

            case "get_application_preview":
            {
                var campaignId = args.TryGetProperty("campaignId", out var cid) ? cid.GetString() : state.CurrentCampaignId;
                var res = await CallToolAsync(userId, "get_application_preview", new { campaignId }, ct);
                toolRuns.Add(new ToolRunDto("get_application_preview", res.Success ? "completed" : "failed", "Retrieved application preview data"));
                if (res.Success) state.LastToolResult = res.ResultJson;
                return res;
            }

            case "update_job_selection":
            {
                var jobId = args.TryGetProperty("jobId", out var jid) ? jid.GetString() ?? string.Empty : string.Empty;
                var selected = !args.TryGetProperty("selected", out var sel) || sel.GetBoolean();
                if (selected && !string.IsNullOrEmpty(jobId) && state.CampaignJobIds.Contains(jobId, StringComparer.Ordinal))
                {
                    if (!state.SelectedJobIds.Contains(jobId, StringComparer.Ordinal))
                        state.SelectedJobIds.Add(jobId);
                }
                else if (!selected && !string.IsNullOrEmpty(jobId))
                {
                    state.SelectedJobIds.Remove(jobId);
                    state.ApprovedJobIds.Remove(jobId);
                }
                toolRuns.Add(new ToolRunDto("update_job_selection", "completed", selected ? $"Selected job {jobId}" : $"Deselected job {jobId}"));
                return new ToolResponse(true, $"{{\"jobId\":\"{jobId}\",\"selected\":{selected.ToString().ToLowerInvariant()}}}", null);
            }

            default:
                return new ToolResponse(false, $"{{\"error\": \"Unknown tool name '{toolName}'\"}}", "Unknown tool");
        }
    }

    private async Task<ToolResponse> CallToolAsync(string userId, string toolName, object args, CancellationToken ct)
    {
        var payload = new
        {
            toolName,
            arguments = args,
            userId
        };
        try
        {
            var res = await _httpClient.PostAsJsonAsync($"{_mcpUrl}/api/v1/mcp/tools/call", payload, ct);
            var body = await res.Content.ReadAsStringAsync(ct);
            if (!res.IsSuccessStatusCode)
            {
                return new ToolResponse(false, body, "Tool call failed");
            }
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            var ok = root.TryGetProperty("success", out var s) && s.ValueKind == JsonValueKind.True;
            var result = root.TryGetProperty("result", out var r) && r.ValueKind == JsonValueKind.String ? r.GetString() ?? string.Empty : string.Empty;
            var err = root.TryGetProperty("error", out var e) && e.ValueKind == JsonValueKind.String ? e.GetString() : string.Empty;
            return new ToolResponse(ok, result, ok ? null : err);
        }
        catch (Exception ex)
        {
            return new ToolResponse(false, string.Empty, ex.Message);
        }
    }

    private static void TraceConversationState(string point, SessionState state, int messageCount)
    {
        Console.WriteLine($"[ChatService Trace] {point} | ConversationId: {state.ConversationId} | SessionId: {state.SessionId} | UserId: {state.UserId} | MessageCount: {messageCount} | CurrentWorkflow: {state.WorkflowState} | CurrentStep: {state.CurrentStep}");
    }

    private static string CreateToolContext(ToolResponse response)
    {
        return JsonSerializer.Serialize(new
        {
            success = response.Success,
            result = ParseJsonOrString(response.ResultJson),
            error = response.Error
        });
    }

    private static object? ParseJsonOrString(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        try
        {
            using var doc = JsonDocument.Parse(value);
            return doc.RootElement.Clone();
        }
        catch
        {
            return value;
        }
    }

    private static List<string> ExtractStringArray(JsonElement args, string propertyName)
    {
        if (!args.TryGetProperty(propertyName, out var property) || property.ValueKind != JsonValueKind.Array)
        {
            return new List<string>();
        }

        return property.EnumerateArray()
            .Where(item => item.ValueKind == JsonValueKind.String)
            .Select(item => item.GetString())
            .Where(item => !string.IsNullOrWhiteSpace(item))
            .Select(item => item!)
            .Distinct(StringComparer.Ordinal)
            .ToList();
    }

    private static bool TryExtractCampaignJobIds(string json, out List<string> jobIds)
    {
        jobIds = new List<string>();
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("jobs", out var jobs) || jobs.ValueKind != JsonValueKind.Array)
            {
                return false;
            }

            jobIds = jobs.EnumerateArray()
                .Where(job => job.TryGetProperty("applicationId", out var id) && id.ValueKind == JsonValueKind.String)
                .Select(job => job.GetProperty("applicationId").GetString())
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Select(id => id!)
                .Distinct(StringComparer.Ordinal)
                .ToList();
            return jobIds.Count > 0;
        }
        catch
        {
            return false;
        }
    }

    private static object GetAvailableToolsSchema()
    {
        return new object[]
        {
            new {
                name = "create_application_campaign",
                description = "Creates a new job campaign for target search query and requested job count.",
                parameters = new {
                    type = "OBJECT",
                    properties = new Dictionary<string, object> {
                        { "query", new { type = "STRING", description = "Job title, keywords, or target role" } },
                        { "count", new { type = "INTEGER", description = "Number of jobs requested" } }
                    },
                    required = new[] { "query" }
                }
            },
            new {
                name = "search_and_rank_jobs",
                description = "Searches, evaluates, and ranks jobs for an existing campaign.",
                parameters = new {
                    type = "OBJECT",
                    properties = new Dictionary<string, object> {
                        { "campaignId", new { type = "STRING", description = "ID of the active campaign" } },
                        { "query", new { type = "STRING", description = "Job search query" } },
                        { "count", new { type = "INTEGER", description = "Number of jobs" } }
                    },
                    required = new[] { "campaignId" }
                }
            },
            new {
                name = "get_campaign",
                description = "Retrieves campaign details and job status recommendations.",
                parameters = new {
                    type = "OBJECT",
                    properties = new Dictionary<string, object> {
                        { "campaignId", new { type = "STRING", description = "Campaign ID" } }
                    },
                    required = new[] { "campaignId" }
                }
            },
            new {
                name = "approve_campaign",
                description = "Records the user's explicit approval for selected valid jobs in a campaign. Call only after the user identifies the jobs to approve.",
                parameters = new {
                    type = "OBJECT",
                    properties = new Dictionary<string, object> {
                        { "campaignId", new { type = "STRING", description = "Campaign ID" } },
                        { "approvedJobIds", new { type = "ARRAY", description = "Selected campaign application IDs approved by the user", items = new { type = "STRING" } } }
                    },
                    required = new[] { "campaignId", "approvedJobIds" }
                }
            },
            new {
                name = "submit_approved_campaign",
                description = "Submits job applications for positions in an approved campaign.",
                parameters = new {
                    type = "OBJECT",
                    properties = new Dictionary<string, object> {
                        { "campaignId", new { type = "STRING", description = "Campaign ID" } }
                    },
                    required = new[] { "campaignId" }
                }
            },
            new {
                name = "fetch_job_url",
                description = "Ingests job description and metadata from a given posting URL.",
                parameters = new {
                    type = "OBJECT",
                    properties = new Dictionary<string, object> {
                        { "url", new { type = "STRING", description = "Job posting URL" } }
                    },
                    required = new[] { "url" }
                }
            },
            new {
                name = "get_candidate_profile",
                description = "Retrieves the candidate's profile, skills, experience, and background.",
                parameters = new {
                    type = "OBJECT",
                    properties = new Dictionary<string, object>()
                }
            },
            new {
                name = "get_resume",
                description = "Retrieves the user's current resume and profile. Call this to check whether the user has a resume before applying.",
                parameters = new {
                    type = "OBJECT",
                    properties = new Dictionary<string, object>()
                }
            },
            new {
                name = "get_job_details",
                description = "Retrieves full details for a specific job by ID, including salary, requirements, and description.",
                parameters = new {
                    type = "OBJECT",
                    properties = new Dictionary<string, object> {
                        { "jobId", new { type = "STRING", description = "Job ID to fetch details for" } }
                    },
                    required = new[] { "jobId" }
                }
            },
            new {
                name = "update_job_selection",
                description = "Selects or deselects a specific job from the current campaign. Use when the user says 'skip job X', 'remove the second one', or selects specific jobs.",
                parameters = new {
                    type = "OBJECT",
                    properties = new Dictionary<string, object> {
                        { "jobId", new { type = "STRING", description = "Job ID to select or deselect" } },
                        { "selected", new { type = "BOOLEAN", description = "true to select, false to deselect/skip" } }
                    },
                    required = new[] { "jobId", "selected" }
                }
            },
            new {
                name = "prepare_application",
                description = "Prepares the full application package (resume + cover letter) for a specific job. Requires a resume on file.",
                parameters = new {
                    type = "OBJECT",
                    properties = new Dictionary<string, object> {
                        { "jobId", new { type = "STRING", description = "Job ID to prepare application for" } },
                        { "resumeId", new { type = "STRING", description = "Resume ID to use" } }
                    },
                    required = new[] { "jobId" }
                }
            },
            new {
                name = "get_application_requirements",
                description = "Fetches the specific requirements needed to apply to a job (forms, documents, questions).",
                parameters = new {
                    type = "OBJECT",
                    properties = new Dictionary<string, object> {
                        { "jobId", new { type = "STRING", description = "Job ID" } }
                    },
                    required = new[] { "jobId" }
                }
            },
            new {
                name = "get_application_status",
                description = "Checks the real-time status of a specific application by ID.",
                parameters = new {
                    type = "OBJECT",
                    properties = new Dictionary<string, object> {
                        { "applicationId", new { type = "STRING", description = "Application ID" } }
                    },
                    required = new[] { "applicationId" }
                }
            },
            new {
                name = "add_experience",
                description = "Adds or updates candidate experience, skill duration, or context in profile.",
                parameters = new {
                    type = "OBJECT",
                    properties = new Dictionary<string, object> {
                        { "skill", new { type = "STRING", description = "Name of the skill" } },
                        { "duration", new { type = "STRING", description = "Duration of experience" } },
                        { "context", new { type = "STRING", description = "Workplace or project context" } }
                    },
                    required = new[] { "skill" }
                }
            },
            new {
                name = "tailor_resume",
                description = "Generates a tailored resume for a specific job ID.",
                parameters = new {
                    type = "OBJECT",
                    properties = new Dictionary<string, object> {
                        { "jobId", new { type = "STRING", description = "Job ID" } }
                    },
                    required = new[] { "jobId" }
                }
            },
            new {
                name = "compile_resume_pdf",
                description = "Compiles a PDF document for a tailored resume ID.",
                parameters = new {
                    type = "OBJECT",
                    properties = new Dictionary<string, object> {
                        { "resumeId", new { type = "STRING", description = "Resume ID" } }
                    },
                    required = new[] { "resumeId" }
                }
            },
            new {
                name = "analyze_ats",
                description = "Performs ATS compatibility scoring on a tailored resume.",
                parameters = new {
                    type = "OBJECT",
                    properties = new Dictionary<string, object> {
                        { "resumeId", new { type = "STRING", description = "Resume ID" } }
                    },
                    required = new[] { "resumeId" }
                }
            },
            new {
                name = "optimize_resume",
                description = "Optimizes tailored resume text to fix ATS gaps.",
                parameters = new {
                    type = "OBJECT",
                    properties = new Dictionary<string, object> {
                        { "resumeId", new { type = "STRING", description = "Resume ID" } }
                    },
                    required = new[] { "resumeId" }
                }
            },
            new {
                name = "pause_campaign",
                description = "Pauses an active job application campaign upon user request.",
                parameters = new {
                    type = "OBJECT",
                    properties = new Dictionary<string, object> {
                        { "campaignId", new { type = "STRING", description = "Campaign ID to pause" } }
                    },
                    required = new[] { "campaignId" }
                }
            },
            new {
                name = "resume_campaign",
                description = "Resumes a paused job application campaign.",
                parameters = new {
                    type = "OBJECT",
                    properties = new Dictionary<string, object> {
                        { "campaignId", new { type = "STRING", description = "Campaign ID to resume" } }
                    },
                    required = new[] { "campaignId" }
                }
            },
            new {
                name = "cancel_application",
                description = "Cancels a specific job application by ID.",
                parameters = new {
                    type = "OBJECT",
                    properties = new Dictionary<string, object> {
                        { "applicationId", new { type = "STRING", description = "ID of the application to cancel" } }
                    },
                    required = new[] { "applicationId" }
                }
            },
            new {
                name = "retry_application",
                description = "Retries a failed job application by ID.",
                parameters = new {
                    type = "OBJECT",
                    properties = new Dictionary<string, object> {
                        { "applicationId", new { type = "STRING", description = "ID of the application to retry" } }
                    },
                    required = new[] { "applicationId" }
                }
            },
            new {
                name = "get_campaign_events",
                description = "Retrieves audit log events for an application campaign.",
                parameters = new {
                    type = "OBJECT",
                    properties = new Dictionary<string, object> {
                        { "campaignId", new { type = "STRING", description = "Campaign ID" } }
                    },
                    required = new[] { "campaignId" }
                }
            },
            new {
                name = "get_application_history",
                description = "Retrieves user's entire application history and campaign statuses.",
                parameters = new {
                    type = "OBJECT",
                    properties = new Dictionary<string, object> { },
                    required = Array.Empty<string>()
                }
            },
            new {
                name = "generate_application_preview",
                description = "Generates application preview data with form pre-fills (name, email, phone, cover letter, direct apply URL) for all approved jobs in a campaign. MUST be called before submission so the user can review their application data.",
                parameters = new {
                    type = "OBJECT",
                    properties = new Dictionary<string, object> {
                        { "campaignId", new { type = "STRING", description = "Campaign ID" } }
                    },
                    required = new[] { "campaignId" }
                }
            },
            new {
                name = "get_application_preview",
                description = "Retrieves previously generated application preview data for user review.",
                parameters = new {
                    type = "OBJECT",
                    properties = new Dictionary<string, object> {
                        { "campaignId", new { type = "STRING", description = "Campaign ID" } }
                    },
                    required = new[] { "campaignId" }
                }
            }
        };
    }

    private static string DetermineResponseType(SessionState state, string message)
    {
        if (state.PendingAction == "SUBMIT_CAMPAIGN" && state.WorkflowState == "WAITING_FOR_FINAL_APPROVAL") return "approval_request";
        if (state.WorkflowState == "SUBMISSION_QUEUED") return "result";
        if (state.WorkflowState == "ERROR" || state.WorkflowState == "FAILED_NO_JOBS" || state.WorkflowState == "FAILED_JOB_FETCH" || state.WorkflowState == "SUBMISSION_FAILED") return "error";
        if (message.Contains('?')) return "question";
        return "message";
    }

    private static bool TryExtractInt(string json, string propName, out int value)
    {
        value = 0;
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty(propName, out var p) && p.ValueKind == JsonValueKind.Number)
            {
                value = p.GetInt32();
                return true;
            }
        }
        catch { }
        return false;
    }

    private static bool TryExtractProperty(string json, string propName, out string value)
    {
        value = string.Empty;
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty(propName, out var p) && p.ValueKind == JsonValueKind.String)
            {
                value = p.GetString() ?? string.Empty;
                return !string.IsNullOrEmpty(value);
            }
        }
        catch { }
        return false;
    }

    private static void ApplyFetchedJob(SessionState state, string resultJson)
    {
        try
        {
            using var doc = JsonDocument.Parse(resultJson);
            var root = doc.RootElement;
            if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("result", out var r) && r.ValueKind == JsonValueKind.String)
            {
                resultJson = r.GetString() ?? resultJson;
                using var inner = JsonDocument.Parse(resultJson);
                root = inner.RootElement;
            }

            if (root.TryGetProperty("id", out var idProp) && idProp.ValueKind == JsonValueKind.String) state.CurrentJobId = idProp.GetString()!;
            if (root.TryGetProperty("title", out var tProp) && tProp.ValueKind == JsonValueKind.String) state.CurrentJobTitle = tProp.GetString()!;
            if (root.TryGetProperty("company", out var cProp) && cProp.ValueKind == JsonValueKind.String) state.CurrentCompany = cProp.GetString()!;
            if (root.TryGetProperty("description", out var dProp) && dProp.ValueKind == JsonValueKind.String) state.CurrentJobDescription = dProp.GetString()!;
        }
        catch { }
    }

    public static string NormalizeSkill(string s) => string.IsNullOrWhiteSpace(s) ? string.Empty : s.Trim().ToLowerInvariant();

    private sealed record ToolResponse(bool Success, string ResultJson, string? Error);
}
