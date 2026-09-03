using System;

namespace ResumeService.Domain;

public class JobApplicationEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid JobApplicationId { get; set; }
    public JobApplication? JobApplication { get; set; }
    public Guid CampaignId { get; set; }
    public string UserId { get; set; } = string.Empty;

    // Event type: CampaignCreated, ApplicationQueued, ApplicationStarted, ResumeSelected, FormStarted, QuestionDetected, UserInputRequested, ResumeUploaded, SubmissionStarted, ApplicationSubmitted, ApplicationFailed, ApplicationRetried, ApplicationCancelled
    public string EventType { get; set; } = string.Empty;

    public string Status { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string MetadataJson { get; set; } = "{}";

    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}
