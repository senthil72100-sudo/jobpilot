using System;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using ProfileService.Application;

namespace ProfileService.Api.Controllers;

[ApiController]
[Route("api/v1/profile")]
public class ProfileController : ControllerBase
{
    private readonly ICandidateProfileService _profileService;

    public ProfileController(ICandidateProfileService profileService)
    {
        _profileService = profileService;
    }

    private Guid GetUserId()
    {
        // Try extracting user ID from gateway header or direct JWT context
        var headerVal = Request.Headers["X-User-Id"].ToString();
        if (Guid.TryParse(headerVal, out var guid))
        {
            return guid;
        }

        var claimVal = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                    ?? User.FindFirst("sub")?.Value;
        if (Guid.TryParse(claimVal, out var userGuid))
        {
            return userGuid;
        }

        // For dev / mock mode if not authenticated
        return Guid.Empty;
    }

    [HttpGet]
    public async Task<IActionResult> GetProfile(CancellationToken ct)
    {
        var userId = GetUserId();
        if (userId == Guid.Empty) return Unauthorized(new { error = "Unauthenticated user identity." });
        var profile = await _profileService.GetByUserIdAsync(userId, ct);
        return Ok(profile);
    }

    [HttpPut("personal")]
    public async Task<IActionResult> UpdatePersonal([FromBody] UpdatePersonalDetailsRequest request, CancellationToken ct)
    {
        var userId = GetUserId();
        var profile = await _profileService.UpdatePersonalDetailsAsync(userId, request, ct);
        return Ok(profile);
    }

    [HttpPut("preferences")]
    public async Task<IActionResult> UpdatePreferences([FromBody] UpdatePreferencesRequest request, CancellationToken ct)
    {
        var userId = GetUserId();
        var profile = await _profileService.UpdatePreferencesAsync(userId, request, ct);
        return Ok(profile);
    }

    [HttpPost("education")]
    public async Task<IActionResult> AddEducation([FromBody] AddEducationRequest request, CancellationToken ct)
    {
        var userId = GetUserId();
        var profile = await _profileService.AddEducationAsync(userId, request, ct);
        return Ok(profile);
    }

    [HttpDelete("education/{id}")]
    public async Task<IActionResult> DeleteEducation(Guid id, CancellationToken ct)
    {
        var userId = GetUserId();
        await _profileService.DeleteEducationAsync(userId, id, ct);
        return NoContent();
    }

    [HttpPost("experience")]
    public async Task<IActionResult> AddExperience([FromBody] AddExperienceRequest request, CancellationToken ct)
    {
        var userId = GetUserId();
        var profile = await _profileService.AddExperienceAsync(userId, request, ct);
        return Ok(profile);
    }

    [HttpDelete("experience/{id}")]
    public async Task<IActionResult> DeleteExperience(Guid id, CancellationToken ct)
    {
        var userId = GetUserId();
        await _profileService.DeleteExperienceAsync(userId, id, ct);
        return NoContent();
    }

    [HttpPost("project")]
    public async Task<IActionResult> AddProject([FromBody] AddProjectRequest request, CancellationToken ct)
    {
        var userId = GetUserId();
        var profile = await _profileService.AddProjectAsync(userId, request, ct);
        return Ok(profile);
    }

    [HttpDelete("project/{id}")]
    public async Task<IActionResult> DeleteProject(Guid id, CancellationToken ct)
    {
        var userId = GetUserId();
        await _profileService.DeleteProjectAsync(userId, id, ct);
        return NoContent();
    }

    [HttpPost("certification")]
    public async Task<IActionResult> AddCertification([FromBody] AddCertificationRequest request, CancellationToken ct)
    {
        var userId = GetUserId();
        var profile = await _profileService.AddCertificationAsync(userId, request, ct);
        return Ok(profile);
    }

    [HttpDelete("certification/{id}")]
    public async Task<IActionResult> DeleteCertification(Guid id, CancellationToken ct)
    {
        var userId = GetUserId();
        await _profileService.DeleteCertificationAsync(userId, id, ct);
        return NoContent();
    }

    [HttpPost("link")]
    public async Task<IActionResult> AddLink([FromBody] AddProfileLinkRequest request, CancellationToken ct)
    {
        var userId = GetUserId();
        var profile = await _profileService.AddLinkAsync(userId, request, ct);
        return Ok(profile);
    }

    [HttpDelete("link/{id}")]
    public async Task<IActionResult> DeleteLink(Guid id, CancellationToken ct)
    {
        var userId = GetUserId();
        await _profileService.DeleteLinkAsync(userId, id, ct);
        return NoContent();
    }
}
