using System;

namespace ProfileService.Domain;

public class Education
{
    public Guid Id { get; private set; }
    public Guid CandidateProfileId { get; private set; }
    public string Degree { get; private set; } = string.Empty;
    public string Institution { get; private set; } = string.Empty;
    public int GraduationYear { get; private set; }
    public string Gpa { get; private set; } = string.Empty;

    private Education() { }

    public static Education Create(Guid candidateProfileId, string degree, string institution, int gradYear, string gpa)
    {
        return new Education
        {
            Id = Guid.NewGuid(),
            CandidateProfileId = candidateProfileId,
            Degree = degree,
            Institution = institution,
            GraduationYear = gradYear,
            Gpa = gpa
        };
    }
}

public class Experience
{
    public Guid Id { get; private set; }
    public Guid CandidateProfileId { get; private set; }
    public string Company { get; private set; } = string.Empty;
    public string Role { get; private set; } = string.Empty;
    public DateTime StartDate { get; private set; }
    public DateTime? EndDate { get; private set; }
    public string Responsibilities { get; private set; } = string.Empty; // description/responsibilities
    public string Achievements { get; private set; } = string.Empty;

    private Experience() { }

    public static Experience Create(Guid candidateProfileId, string company, string role, DateTime startDate, DateTime? endDate, string responsibilities, string achievements)
    {
        return new Experience
        {
            Id = Guid.NewGuid(),
            CandidateProfileId = candidateProfileId,
            Company = company,
            Role = role,
            StartDate = startDate,
            EndDate = endDate,
            Responsibilities = responsibilities,
            Achievements = achievements
        };
    }
}

public class Project
{
    public Guid Id { get; private set; }
    public Guid CandidateProfileId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public string Technologies { get; private set; } = string.Empty; // comma separated
    public string Achievements { get; private set; } = string.Empty;

    private Project() { }

    public static Project Create(Guid candidateProfileId, string name, string description, string technologies, string achievements)
    {
        return new Project
        {
            Id = Guid.NewGuid(),
            CandidateProfileId = candidateProfileId,
            Name = name,
            Description = description,
            Technologies = technologies,
            Achievements = achievements
        };
    }
}

public class Certification
{
    public Guid Id { get; private set; }
    public Guid CandidateProfileId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string Organization { get; private set; } = string.Empty;
    public DateTime Date { get; private set; }

    private Certification() { }

    public static Certification Create(Guid candidateProfileId, string name, string organization, DateTime date)
    {
        return new Certification
        {
            Id = Guid.NewGuid(),
            CandidateProfileId = candidateProfileId,
            Name = name,
            Organization = organization,
            Date = date
        };
    }
}

public class ProfileLink
{
    public Guid Id { get; private set; }
    public Guid CandidateProfileId { get; private set; }
    public string Type { get; private set; } = string.Empty; // github, linkedin, portfolio, etc.
    public string Url { get; private set; } = string.Empty;

    private ProfileLink() { }

    public static ProfileLink Create(Guid candidateProfileId, string type, string url)
    {
        return new ProfileLink
        {
            Id = Guid.NewGuid(),
            CandidateProfileId = candidateProfileId,
            Type = type,
            Url = url
        };
    }
}
