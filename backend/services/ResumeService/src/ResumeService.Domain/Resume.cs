using System;

namespace ResumeService.Domain;

public class Resume
{
    public Guid Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string? JobId { get; set; }
    public string? JobTitle { get; set; }
    public string? Company { get; set; }
    public string StructuredContent { get; set; } = string.Empty; // JSON
    public string LatexCode { get; set; } = string.Empty;
    public string? PdfPath { get; set; }
    public string Status { get; set; } = "Draft"; // "Draft", "Tailored", "Compiled", "Preparing", "ReadyForReview", "Submitted"
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public string? AtsAnalysis { get; set; }
    public string? CoverLetter { get; set; }
    public string? ConfirmationToken { get; set; }
    public DateTime? ConfirmationTokenExpiresAt { get; set; }
}
