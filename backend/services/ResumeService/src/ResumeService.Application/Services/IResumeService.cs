using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using ResumeService.Domain;

namespace ResumeService.Application.Services;

public interface IResumeService
{
    Task<Resume> TailorResumeAsync(string userId, string? jobId, CancellationToken ct = default);
    Task<Resume?> GetResumeByIdAsync(Guid id, CancellationToken ct = default);
    Task<List<Resume>> GetUserResumesAsync(string userId, CancellationToken ct = default);
    
    // Phase 3 & 4 & 5
    Task<string> AnalyzeAtsAsync(Guid resumeId, CancellationToken ct = default);
    Task<Resume> OptimizeForAtsAsync(Guid resumeId, CancellationToken ct = default);
    Task<string> GenerateCoverLetterAsync(Guid resumeId, CancellationToken ct = default);
    Task<Resume> PrepareApplicationAsync(Guid resumeId, CancellationToken ct = default);
    Task<string> ConfirmApplicationAsync(Guid resumeId, CancellationToken ct = default);
    Task<Resume> SubmitApplicationAsync(Guid resumeId, string token, CancellationToken ct = default);
    Task<Resume> UpdateStatusAsync(Guid resumeId, string newStatus, CancellationToken ct = default);
    Task<Resume> SavePdfAsync(Guid resumeId, byte[] pdfBytes, CancellationToken ct = default);
    Task<string?> GetPdfPathAsync(Guid resumeId, CancellationToken ct = default);
}
