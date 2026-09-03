using System;
using System.Threading;
using System.Threading.Tasks;

namespace ProfileService.Application;

public interface ICandidateProfileService
{
    Task<CandidateProfileDto> GetByUserIdAsync(Guid userId, CancellationToken ct = default);
    Task<CandidateProfileDto> UpdatePersonalDetailsAsync(Guid userId, UpdatePersonalDetailsRequest request, CancellationToken ct = default);
    Task<CandidateProfileDto> UpdatePreferencesAsync(Guid userId, UpdatePreferencesRequest request, CancellationToken ct = default);
    Task<CandidateProfileDto> AddEducationAsync(Guid userId, AddEducationRequest request, CancellationToken ct = default);
    Task<CandidateProfileDto> AddExperienceAsync(Guid userId, AddExperienceRequest request, CancellationToken ct = default);
    Task<CandidateProfileDto> AddProjectAsync(Guid userId, AddProjectRequest request, CancellationToken ct = default);
    Task<CandidateProfileDto> AddCertificationAsync(Guid userId, AddCertificationRequest request, CancellationToken ct = default);
    Task<CandidateProfileDto> AddLinkAsync(Guid userId, AddProfileLinkRequest request, CancellationToken ct = default);
    
    Task DeleteEducationAsync(Guid userId, Guid id, CancellationToken ct = default);
    Task DeleteExperienceAsync(Guid userId, Guid id, CancellationToken ct = default);
    Task DeleteProjectAsync(Guid userId, Guid id, CancellationToken ct = default);
    Task DeleteCertificationAsync(Guid userId, Guid id, CancellationToken ct = default);
    Task DeleteLinkAsync(Guid userId, Guid id, CancellationToken ct = default);
}
