using System;
using System.Collections.Generic;

namespace ResumeService.Domain;

public class JobApplication
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CampaignId { get; set; }
    public ApplicationCampaign? Campaign { get; set; }
    
    public string JobId { get; set; } = string.Empty;
    public string JobUrl { get; set; } = string.Empty;
    public string JobTitle { get; set; } = string.Empty;
    public string Company { get; set; } = string.Empty;
    
    // JSON details of the job requirements, etc.
    public string JobDetails { get; set; } = string.Empty; 
    
    public int MatchScore { get; set; }
    
    public Guid? ResumeId { get; set; }
    public Resume? Resume { get; set; }
    
    // Status: DISCOVERED, QUEUED, STARTING, RUNNING, FORM_FILLING, RESUME_UPLOADING, QUESTION_DETECTED, WAITING_FOR_USER, SUBMITTING, SUBMITTED, FAILED, RETRYING, CANCELLED, SKIPPED, REJECTED
    public string Status { get; set; } = "DISCOVERED";
    
    public string? ExternalSubmissionId { get; set; }
    public string? ErrorMessage { get; set; }
    public string? UserActionDetails { get; set; }
    
    // Hybrid application: pre-filled form data, cover letter, and direct apply link
    public string? ApplicationFormData { get; set; }  // JSON: {firstName, lastName, email, phone, location, skills, summary, ...}
    public string? CoverLetter { get; set; }
    public string? DirectApplyUrl { get; set; }  // URL with pre-filled query params where supported
    
    public int AttemptCount { get; set; } = 0;
    public int MaxAttempts { get; set; } = 3;
    
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<JobApplicationEvent> Events { get; set; } = new List<JobApplicationEvent>();
}
