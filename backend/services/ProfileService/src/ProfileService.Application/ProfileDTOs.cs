using System;
using System.Collections.Generic;

namespace ProfileService.Application;

public record EducationDto(Guid Id, string Degree, string Institution, int GraduationYear, string Gpa);
public record ExperienceDto(Guid Id, string Company, string Role, DateTime StartDate, DateTime? EndDate, string Responsibilities, string Achievements);
public record ProjectDto(Guid Id, string Name, string Description, string Technologies, string Achievements);
public record CertificationDto(Guid Id, string Name, string Organization, DateTime Date);
public record ProfileLinkDto(Guid Id, string Type, string Url);

public record CandidateProfileDto(
    Guid Id,
    Guid UserId,
    string FirstName,
    string LastName,
    string Email,
    string Phone,
    string Location,
    List<EducationDto> Education,
    List<ExperienceDto> Experience,
    List<ProjectDto> Projects,
    List<CertificationDto> Certifications,
    List<ProfileLinkDto> Links,
    string DesiredRoles,
    string DesiredLocations,
    string RemotePreference,
    string ExperienceLevel,
    string SalaryPreference
);

public record UpdatePersonalDetailsRequest(string FirstName, string LastName, string Phone, string Location);
public record UpdatePreferencesRequest(string DesiredRoles, string DesiredLocations, string RemotePreference, string ExperienceLevel, string SalaryPreference);
public record AddEducationRequest(string Degree, string Institution, int GraduationYear, string Gpa);
public record AddExperienceRequest(string Company, string Role, DateTime StartDate, DateTime? EndDate, string Responsibilities, string Achievements);
public record AddProjectRequest(string Name, string Description, string Technologies, string Achievements);
public record AddCertificationRequest(string Name, string Organization, DateTime Date);
public record AddProfileLinkRequest(string Type, string Url);
