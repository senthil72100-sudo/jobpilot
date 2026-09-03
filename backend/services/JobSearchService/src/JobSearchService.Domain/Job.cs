using System;

namespace JobSearchService.Domain;

public class Job
{
    public Guid Id { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string Company { get; private set; } = string.Empty;
    public string Location { get; private set; } = string.Empty;
    public string EmploymentType { get; private set; } = string.Empty; // Full-time, contract, part-time, etc.
    public string ExperienceRequired { get; private set; } = string.Empty;
    public string Salary { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public string Skills { get; private set; } = string.Empty; // Comma separated for MVP simple structure
    public string Source { get; private set; } = string.Empty; // Tavily, Adzuna, Mock, etc.
    public string SourceUrl { get; private set; } = string.Empty;
    public DateTime? PostedDate { get; private set; }
    public string ApplicationUrl { get; private set; } = string.Empty;
    public DateTime DiscoveredAt { get; private set; }

    private Job() { } // EF Core

    public static Job Create(
        string title,
        string company,
        string location,
        string employmentType,
        string experienceRequired,
        string salary,
        string description,
        string skills,
        string source,
        string sourceUrl,
        DateTime? postedDate,
        string applicationUrl)
    {
        return new Job
        {
            Id = Guid.NewGuid(),
            Title = title ?? string.Empty,
            Company = company ?? string.Empty,
            Location = location ?? string.Empty,
            EmploymentType = employmentType ?? string.Empty,
            ExperienceRequired = experienceRequired ?? string.Empty,
            Salary = salary ?? string.Empty,
            Description = description ?? string.Empty,
            Skills = skills ?? string.Empty,
            Source = source ?? string.Empty,
            SourceUrl = sourceUrl ?? string.Empty,
            PostedDate = postedDate ?? DateTime.UtcNow,
            ApplicationUrl = applicationUrl ?? string.Empty,
            DiscoveredAt = DateTime.UtcNow
        };
    }
}
