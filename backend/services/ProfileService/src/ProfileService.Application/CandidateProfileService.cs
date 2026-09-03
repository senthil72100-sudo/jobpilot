using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using ProfileService.Domain;

namespace ProfileService.Application;

public class CandidateProfileService : ICandidateProfileService
{
    private readonly IProfileDbContext _db;

    public CandidateProfileService(IProfileDbContext db)
    {
        _db = db;
    }

    private async Task<CandidateProfile> GetOrCreateProfileAsync(Guid userId, CancellationToken ct)
    {
        var profile = await _db.CandidateProfiles
            .Include(p => p.EducationList)
            .Include(p => p.ExperienceList)
            .Include(p => p.ProjectList)
            .Include(p => p.CertificationList)
            .Include(p => p.LinkList)
            .FirstOrDefaultAsync(p => p.UserId == userId, ct);

        if (profile == null)
        {
            // Simple default profile, would fetch names/email if integration existed or leave empty
            profile = CandidateProfile.Create(userId, "", "", "");
            _db.CandidateProfiles.Add(profile);
            await _db.SaveChangesAsync(ct);
        }

        return profile;
    }

    private static CandidateProfileDto MapToDto(CandidateProfile p)
    {
        return new CandidateProfileDto(
            p.Id,
            p.UserId,
            p.FirstName,
            p.LastName,
            p.Email,
            p.Phone,
            p.Location,
            p.EducationList.Select(e => new EducationDto(e.Id, e.Degree, e.Institution, e.GraduationYear, e.Gpa)).ToList(),
            p.ExperienceList.Select(e => new ExperienceDto(e.Id, e.Company, e.Role, e.StartDate, e.EndDate, e.Responsibilities, e.Achievements)).ToList(),
            p.ProjectList.Select(pr => new ProjectDto(pr.Id, pr.Name, pr.Description, pr.Technologies, pr.Achievements)).ToList(),
            p.CertificationList.Select(c => new CertificationDto(c.Id, c.Name, c.Organization, c.Date)).ToList(),
            p.LinkList.Select(l => new ProfileLinkDto(l.Id, l.Type, l.Url)).ToList(),
            p.DesiredRoles,
            p.DesiredLocations,
            p.RemotePreference,
            p.ExperienceLevel,
            p.SalaryPreference
        );
    }

    public async Task<CandidateProfileDto> GetByUserIdAsync(Guid userId, CancellationToken ct = default)
    {
        var profile = await GetOrCreateProfileAsync(userId, ct);
        return MapToDto(profile);
    }

    public async Task<CandidateProfileDto> UpdatePersonalDetailsAsync(Guid userId, UpdatePersonalDetailsRequest request, CancellationToken ct = default)
    {
        var profile = await GetOrCreateProfileAsync(userId, ct);
        profile.UpdatePersonalDetails(request.FirstName, request.LastName, request.Phone, request.Location);
        await _db.SaveChangesAsync(ct);
        return MapToDto(profile);
    }

    public async Task<CandidateProfileDto> UpdatePreferencesAsync(Guid userId, UpdatePreferencesRequest request, CancellationToken ct = default)
    {
        var profile = await GetOrCreateProfileAsync(userId, ct);
        profile.UpdatePreferences(request.DesiredRoles, request.DesiredLocations, request.RemotePreference, request.ExperienceLevel, request.SalaryPreference);
        await _db.SaveChangesAsync(ct);
        return MapToDto(profile);
    }

    public async Task<CandidateProfileDto> AddEducationAsync(Guid userId, AddEducationRequest request, CancellationToken ct = default)
    {
        var profile = await GetOrCreateProfileAsync(userId, ct);
        var edu = Education.Create(profile.Id, request.Degree, request.Institution, request.GraduationYear, request.Gpa);
        _db.Educations.Add(edu);
        await _db.SaveChangesAsync(ct);
        return MapToDto(profile);
    }

    public async Task<CandidateProfileDto> AddExperienceAsync(Guid userId, AddExperienceRequest request, CancellationToken ct = default)
    {
        var profile = await GetOrCreateProfileAsync(userId, ct);
        var exp = Experience.Create(profile.Id, request.Company, request.Role, ToUtc(request.StartDate), ToUtc(request.EndDate), request.Responsibilities, request.Achievements);
        _db.Experiences.Add(exp);
        await _db.SaveChangesAsync(ct);
        return MapToDto(profile);
    }

    public async Task<CandidateProfileDto> AddProjectAsync(Guid userId, AddProjectRequest request, CancellationToken ct = default)
    {
        var profile = await GetOrCreateProfileAsync(userId, ct);
        var prj = Project.Create(profile.Id, request.Name, request.Description, request.Technologies, request.Achievements);
        _db.Projects.Add(prj);
        await _db.SaveChangesAsync(ct);
        return MapToDto(profile);
    }

    public async Task<CandidateProfileDto> AddCertificationAsync(Guid userId, AddCertificationRequest request, CancellationToken ct = default)
    {
        var profile = await GetOrCreateProfileAsync(userId, ct);
        var cert = Certification.Create(profile.Id, request.Name, request.Organization, ToUtc(request.Date));
        _db.Certifications.Add(cert);
        await _db.SaveChangesAsync(ct);
        return MapToDto(profile);
    }

    public async Task<CandidateProfileDto> AddLinkAsync(Guid userId, AddProfileLinkRequest request, CancellationToken ct = default)
    {
        var profile = await GetOrCreateProfileAsync(userId, ct);
        var link = ProfileLink.Create(profile.Id, request.Type, request.Url);
        _db.ProfileLinks.Add(link);
        await _db.SaveChangesAsync(ct);
        return MapToDto(profile);
    }

    public async Task DeleteEducationAsync(Guid userId, Guid id, CancellationToken ct = default)
    {
        var profile = await GetOrCreateProfileAsync(userId, ct);
        var item = profile.EducationList.FirstOrDefault(e => e.Id == id);
        if (item != null)
        {
            profile.EducationList.Remove(item);
            await _db.SaveChangesAsync(ct);
        }
    }

    public async Task DeleteExperienceAsync(Guid userId, Guid id, CancellationToken ct = default)
    {
        var profile = await GetOrCreateProfileAsync(userId, ct);
        var item = profile.ExperienceList.FirstOrDefault(e => e.Id == id);
        if (item != null)
        {
            profile.ExperienceList.Remove(item);
            await _db.SaveChangesAsync(ct);
        }
    }

    public async Task DeleteProjectAsync(Guid userId, Guid id, CancellationToken ct = default)
    {
        var profile = await GetOrCreateProfileAsync(userId, ct);
        var item = profile.ProjectList.FirstOrDefault(e => e.Id == id);
        if (item != null)
        {
            profile.ProjectList.Remove(item);
            await _db.SaveChangesAsync(ct);
        }
    }

    public async Task DeleteCertificationAsync(Guid userId, Guid id, CancellationToken ct = default)
    {
        var profile = await GetOrCreateProfileAsync(userId, ct);
        var item = profile.CertificationList.FirstOrDefault(e => e.Id == id);
        if (item != null)
        {
            profile.CertificationList.Remove(item);
            await _db.SaveChangesAsync(ct);
        }
    }

    public async Task DeleteLinkAsync(Guid userId, Guid id, CancellationToken ct = default)
    {
        var profile = await GetOrCreateProfileAsync(userId, ct);
        var item = profile.LinkList.FirstOrDefault(e => e.Id == id);
        if (item != null)
        {
            profile.LinkList.Remove(item);
            await _db.SaveChangesAsync(ct);
        }
    }

    private static DateTime? ToUtc(DateTime? value)
    {
        if (value == null) return null;
        return ToUtc(value.Value);
    }

    private static DateTime ToUtc(DateTime value)
    {
        return value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
        };
    }
}
