using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using JobSearchService.Application;
using JobSearchService.Domain;

namespace JobSearchService.Infrastructure.Providers;

public class MockJobProvider : IJobProvider
{
    public string SourceName => "MockProvider";

    private readonly List<Job> _mockJobs = new()
    {
        Job.Create(
            "Python Backend Engineer",
            "TechFlow Systems",
            "Chennai, Tamil Nadu",
            "Full-time",
            "2-4 years",
            "₹12,00,000 - ₹18,00,000",
            "We are looking for a Python Backend Engineer with strong expertise in FastAPI, PostgreSQL, and Docker. You will build high-performance APIs and microservices for our cloud platforms.",
            "Python, FastAPI, PostgreSQL, Docker, Redis",
            "MockProvider",
            "https://mockjobs.com/python-backend-engineer",
            DateTime.UtcNow.AddDays(-2),
            "https://mockjobs.com/python-backend-engineer/apply"
        ),
        Job.Create(
            "Senior Python Developer",
            "AlphaAI Solutions",
            "Remote (India)",
            "Full-time",
            "5+ years",
            "₹25,00,000 - ₹35,00,000",
            "Join our core AI team. Build scalable data pipelines and backend systems utilizing Python, Celery, Redis, and AWS. Prior experience with NLP models is a huge plus.",
            "Python, Django, AWS, Celery, Redis, NLP",
            "MockProvider",
            "https://mockjobs.com/senior-python-dev",
            DateTime.UtcNow.AddDays(-1),
            "https://mockjobs.com/senior-python-dev/apply"
        ),
        Job.Create(
            "C# .NET Software Engineer",
            "EnterpriseCore Tech",
            "Bangalore, India",
            "Full-time",
            "1-3 years",
            "₹8,00,000 - ₹12,00,000",
            "Looking for a junior to mid-level .NET developer. Experienced with ASP.NET Core, EF Core, and PostgreSQL. You will help migrate our legacy systems to a modern microservices architecture.",
            "C#, .NET, ASP.NET Core, EF Core, PostgreSQL",
            "MockProvider",
            "https://mockjobs.com/dotnet-engineer",
            DateTime.UtcNow.AddDays(-3),
            "https://mockjobs.com/dotnet-engineer/apply"
        )
    };

    public Task<IEnumerable<Job>> SearchJobsAsync(string query, int limit = 10, CancellationToken ct = default)
    {
        var normalized = query.ToLowerInvariant().Trim();
        var matches = _mockJobs
            .Where(j => j.Title.ToLower().Contains(normalized) || 
                        j.Description.ToLower().Contains(normalized) || 
                        j.Skills.ToLower().Contains(normalized) ||
                        j.SourceUrl.ToLower().Contains(normalized) ||
                        j.ApplicationUrl.ToLower().Contains(normalized))
            .Take(limit);

        return Task.FromResult(matches);
    }
}

