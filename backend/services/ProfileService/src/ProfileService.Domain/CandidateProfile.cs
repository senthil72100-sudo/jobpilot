using System;
using System.Collections.Generic;

namespace ProfileService.Domain;

public class CandidateProfile
{
    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public string FirstName { get; private set; } = string.Empty;
    public string LastName { get; private set; } = string.Empty;
    public string Email { get; private set; } = string.Empty;
    public string Phone { get; private set; } = string.Empty;
    public string Location { get; private set; } = string.Empty;

    public List<Education> EducationList { get; private set; } = new();
    public List<Experience> ExperienceList { get; private set; } = new();
    public List<Project> ProjectList { get; private set; } = new();
    public List<Certification> CertificationList { get; private set; } = new();
    public List<ProfileLink> LinkList { get; private set; } = new();

    public string DesiredRoles { get; private set; } = string.Empty; // comma separated
    public string DesiredLocations { get; private set; } = string.Empty; // comma separated
    public string RemotePreference { get; private set; } = string.Empty; // remote, hybrid, onsite
    public string ExperienceLevel { get; private set; } = string.Empty;
    public string SalaryPreference { get; private set; } = string.Empty;

    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }

    private CandidateProfile() { } // EF Core

    public static CandidateProfile Create(Guid userId, string firstName, string lastName, string email)
    {
        return new CandidateProfile
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            FirstName = firstName,
            LastName = lastName,
            Email = email,
            CreatedAt = DateTime.UtcNow
        };
    }

    public void UpdatePersonalDetails(string firstName, string lastName, string phone, string location)
    {
        FirstName = firstName;
        LastName = lastName;
        Phone = phone;
        Location = location;
        UpdatedAt = DateTime.UtcNow;
    }

    public void UpdatePreferences(string desiredRoles, string desiredLocations, string remotePref, string expLevel, string salaryPref)
    {
        DesiredRoles = desiredRoles;
        DesiredLocations = desiredLocations;
        RemotePreference = remotePref;
        ExperienceLevel = expLevel;
        SalaryPreference = salaryPref;
        UpdatedAt = DateTime.UtcNow;
    }
}
