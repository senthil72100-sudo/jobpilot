using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using JobSearchService.Application;

namespace JobSearchService.Api.Controllers;

[ApiController]
[Route("api/v1/jobs")]
public class JobsController : ControllerBase
{
    private readonly IJobSearchService _searchService;

    public JobsController(IJobSearchService searchService)
    {
        _searchService = searchService;
    }

    [HttpPost("search")]
    public async Task<IActionResult> Search([FromBody] JobSearchRequest request, CancellationToken ct)
    {
        var results = await _searchService.SearchAsync(request, ct);
        return Ok(results);
    }

    [HttpPost("fetch-url")]
    public async Task<IActionResult> FetchUrl([FromBody] FetchUrlRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Url))
        {
            return BadRequest(new { code = "INVALID_URL", message = "Job URL cannot be empty." });
        }

        try
        {
            var job = await _searchService.FetchUrlAsync(request.Url, ct);
            return Ok(job);
        }
        catch (Exception ex)
        {
            return BadRequest(new { code = "FETCH_FAILED", message = $"Extraction error: {ex.Message}. Please paste the complete job description here." });
        }
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        try
        {
            var job = await _searchService.GetByIdAsync(id, ct);
            return Ok(job);
        }
        catch (KeyNotFoundException)
        {
            return NotFound(new { code = "JOB_NOT_FOUND", message = $"Job with ID {id} was not found." });
        }
    }
}

public class FetchUrlRequest
{
    public string Url { get; set; } = string.Empty;
}
