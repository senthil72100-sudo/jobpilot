using System;
using System.Collections.Generic;

namespace AiOrchestrator.Application;

public class SessionState
{
    public string UserId { get; set; } = string.Empty;
    public string SessionId { get; set; } = string.Empty;
    public string ConversationId { get; set; } = string.Empty;
    public bool IsExplicitlyInitialized { get; set; }
    public string WorkflowState { get; set; } = "WAITING_FOR_JOB";
    public string CurrentStep { get; set; } = "AWAITING_USER_MESSAGE";

    public string CurrentJobId { get; set; } = string.Empty;
    public string CurrentJobUrl { get; set; } = string.Empty;
    public string CurrentJobTitle { get; set; } = string.Empty;
    public string CurrentCompany { get; set; } = string.Empty;
    public string CurrentJobDescription { get; set; } = string.Empty;
    public string CurrentJobRequirements { get; set; } = string.Empty;

    public List<string> RequiredSkills { get; set; } = new();
    public List<string> PreferredSkills { get; set; } = new();
    public List<string> ExperienceRequirements { get; set; } = new();
    public List<string> EducationRequirements { get; set; } = new();
    public List<string> JobKeywords { get; set; } = new();

    public string ProfileSnapshot { get; set; } = string.Empty;
    public string ProfileVersion { get; set; } = string.Empty;
    public DateTime? ProfileFetchedAt { get; set; }

    public List<string> MatchedRequirements { get; set; } = new();
    public List<string> MissingRequirements { get; set; } = new();
    public List<string> UnverifiedRequirements { get; set; } = new();
    public List<string> WeakRequirements { get; set; } = new();

    public List<string> AskedQuestions { get; set; } = new();
    public List<string> AnsweredQuestions { get; set; } = new();
    public List<string> VerifiedFacts { get; set; } = new();
    public List<string> RejectedFacts { get; set; } = new();

    public string CurrentResumeId { get; set; } = string.Empty;
    public string CurrentPdfUrl { get; set; } = string.Empty;
    public string CurrentATSResult { get; set; } = string.Empty;
    public string PendingRequirement { get; set; } = string.Empty;
    public int PreviousATSScore { get; set; } = 0;
    public bool OptimizationRequested { get; set; } = false;

    public string CurrentCampaignId { get; set; } = string.Empty;
    public string CurrentCampaignQuery { get; set; } = string.Empty;
    public int RequestedJobCount { get; set; } = 0;
    public List<string> CampaignJobIds { get; set; } = new();

    public List<string> SelectedJobIds { get; set; } = new();
    public List<string> ApprovedJobIds { get; set; } = new();
    public List<string> RejectedJobIds { get; set; } = new();

    public string PendingAction { get; set; } = string.Empty;
    public string PendingApproval { get; set; } = string.Empty;
    public string PendingApprovalPayload { get; set; } = string.Empty;

    public string LastAssistantAction { get; set; } = string.Empty;
    public string LastToolResult { get; set; } = string.Empty;
    public string ConversationSummary { get; set; } = string.Empty;
    public string Status { get; set; } = "ACTIVE";

    public List<LLMMessage> History { get; set; } = new();

    public DateTime LastUpdated { get; set; } = DateTime.UtcNow;
}
