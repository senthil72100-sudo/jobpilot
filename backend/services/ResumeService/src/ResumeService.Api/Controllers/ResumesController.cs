using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using ResumeService.Application.Services;

namespace ResumeService.Api.Controllers;

[ApiController]
[Route("api/v1/resumes")]
public class ResumesController : ControllerBase
{
    private readonly IResumeService _resumeService;
    private readonly IConfiguration _config;

    public ResumesController(IResumeService resumeService, IConfiguration config)
    {
        _resumeService = resumeService;
        _config = config;
    }

    [HttpGet]
    public async Task<IActionResult> GetUserResumes(CancellationToken ct)
    {
        var userId = Request.Headers["X-User-Id"].ToString();
        if (string.IsNullOrEmpty(userId))
        {
            userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
                  ?? User.FindFirst("sub")?.Value;
        }
        if (string.IsNullOrEmpty(userId))
        {
            userId = "guest-user-session";
        }

        var resumes = await _resumeService.GetUserResumesAsync(userId, ct);
        return Ok(resumes);
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetResume(Guid id, CancellationToken ct)
    {
        var resume = await _resumeService.GetResumeByIdAsync(id, ct);
        if (resume == null)
        {
            return NotFound(new { message = "Resume not found." });
        }
        return Ok(resume);
    }

    [HttpPost("generate")]
    public async Task<IActionResult> GenerateTailoredResume([FromBody] GenerateResumeRequest request, CancellationToken ct)
    {
        var userId = Request.Headers["X-User-Id"].ToString();
        if (string.IsNullOrEmpty(userId))
        {
            userId = "guest-user-session";
        }

        try
        {
            var resume = await _resumeService.TailorResumeAsync(userId, request.JobId, ct);
            return Ok(resume);
        }
        catch (Exception ex)
        {
            return BadRequest(new { message = $"Failed to generate resume: {ex.Message}" });
        }
    }

    [HttpPost("{id}/ats-analysis")]
    public async Task<IActionResult> AnalyzeAts(Guid id, CancellationToken ct)
    {
        try
        {
            var analysis = await _resumeService.AnalyzeAtsAsync(id, ct);
            return Ok(JsonSerializer.Deserialize<object>(analysis));
        }
        catch (Exception ex)
        {
            return BadRequest(new { message = $"ATS Analysis failed: {ex.Message}" });
        }
    }

    [HttpPost("{id}/optimize")]
    public async Task<IActionResult> OptimizeForAts(Guid id, CancellationToken ct)
    {
        try
        {
            var resume = await _resumeService.OptimizeForAtsAsync(id, ct);
            return Ok(resume);
        }
        catch (Exception ex)
        {
            return BadRequest(new { message = $"Optimization failed: {ex.Message}" });
        }
    }

    [HttpPost("{id}/cover-letter")]
    public async Task<IActionResult> GenerateCoverLetter(Guid id, CancellationToken ct)
    {
        try
        {
            var letter = await _resumeService.GenerateCoverLetterAsync(id, ct);
            return Ok(new { coverLetter = letter });
        }
        catch (Exception ex)
        {
            return BadRequest(new { message = $"Failed to generate cover letter: {ex.Message}" });
        }
    }

    [HttpPost("{id}/prepare")]
    public async Task<IActionResult> PrepareApplication(Guid id, CancellationToken ct)
    {
        try
        {
            var resume = await _resumeService.PrepareApplicationAsync(id, ct);
            return Ok(resume);
        }
        catch (Exception ex)
        {
            return BadRequest(new { message = $"Failed to prepare application: {ex.Message}" });
        }
    }

    [HttpPost("{id}/confirm")]
    public async Task<IActionResult> ConfirmApplication(Guid id, CancellationToken ct)
    {
        try
        {
            var token = await _resumeService.ConfirmApplicationAsync(id, ct);
            return Ok(new { token });
        }
        catch (Exception ex)
        {
            return BadRequest(new { message = $"Failed to confirm application: {ex.Message}" });
        }
    }

    [HttpPost("{id}/submit")]
    public async Task<IActionResult> SubmitApplication(Guid id, [FromBody] SubmitApplicationRequest request, CancellationToken ct)
    {
        try
        {
            var resume = await _resumeService.SubmitApplicationAsync(id, request.Token, ct);
            return Ok(resume);
        }
        catch (Exception ex)
        {
            return BadRequest(new { message = $"Failed to submit application: {ex.Message}" });
        }
    }

    [HttpPatch("{id}/status")]
    public async Task<IActionResult> UpdateStatus(Guid id, [FromBody] UpdateStatusRequest request, CancellationToken ct)
    {
        try
        {
            var resume = await _resumeService.UpdateStatusAsync(id, request.Status, ct);
            return Ok(resume);
        }
        catch (Exception ex)
        {
            return BadRequest(new { message = $"Failed to update application status: {ex.Message}" });
        }
    }

    [HttpPost("{id}/pdf")]
    [RequestSizeLimit(20_000_000)]
    public async Task<IActionResult> UploadPdf(Guid id, CancellationToken ct)
    {
        try
        {
            using var ms = new MemoryStream();
            await Request.Body.CopyToAsync(ms, ct);
            var pdfBytes = ms.ToArray();
            var resume = await _resumeService.SavePdfAsync(id, pdfBytes, ct);
            return Ok(new { pdfUrl = $"/api/v1/resumes/{id}/pdf", status = resume.Status });
        }
        catch (Exception ex)
        {
            return BadRequest(new { message = $"Failed to save PDF: {ex.Message}" });
        }
    }

    [HttpGet("{id}/pdf")]
    public async Task<IActionResult> DownloadPdf(Guid id, CancellationToken ct)
    {
        var pdfPath = await _resumeService.GetPdfPathAsync(id, ct);
        if (string.IsNullOrEmpty(pdfPath))
        {
            return NotFound(new { message = "PDF not compiled for this resume." });
        }

        var dir = _config["Storage:PdfDir"] ?? Path.Combine(AppContext.BaseDirectory, "pdf");
        var fullPath = Path.Combine(dir, pdfPath);
        if (!System.IO.File.Exists(fullPath))
        {
            return NotFound(new { message = "PDF file not found on disk." });
        }

        var bytes = await System.IO.File.ReadAllBytesAsync(fullPath, ct);
        return File(bytes, "application/pdf", $"resume-{id}.pdf");
    }
}

public class GenerateResumeRequest
{
    public string? JobId { get; set; }
}

public class SubmitApplicationRequest
{
    public string Token { get; set; } = string.Empty;
}

public class UpdateStatusRequest
{
    public string Status { get; set; } = string.Empty;
}
