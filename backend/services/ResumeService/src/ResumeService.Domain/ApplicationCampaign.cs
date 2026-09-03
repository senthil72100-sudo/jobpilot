using System;
using System.Collections.Generic;

namespace ResumeService.Domain;

public class ApplicationCampaign
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string UserId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public int RequestedJobCount { get; set; }
    
    // Status: SEARCHING, ANALYZING, WAITING_FOR_USER, PREPARING, READY_FOR_APPROVAL, WAITING_FOR_APPROVAL, SUBMITTING, COMPLETED, CANCELLED, PARTIALLY_COMPLETED, FAILED
    public string Status { get; set; } = "SEARCHING"; 
    
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<JobApplication> Applications { get; set; } = new List<JobApplication>();
}
