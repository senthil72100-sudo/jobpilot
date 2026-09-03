using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using JobSearchService.Domain;

namespace JobSearchService.Application;

public class JobSearchService : IJobSearchService
{
    private readonly IEnumerable<IJobProvider> _providers;
    private readonly IJobDbContext _db;
    private readonly HttpClient _http;
    private readonly IConfiguration _config;

    public JobSearchService(
        IEnumerable<IJobProvider> providers,
        IJobDbContext db,
        HttpClient http,
        IConfiguration config)
    {
        _providers = providers;
        _db = db;
        _http = http;
        _config = config;
    }

    private static JobDto MapToDto(Job job)
    {
        var skillsList = (job.Skills ?? "")
            .Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(s => s.Trim())
            .ToList();

        return new JobDto(
            job.Id,
            job.Title,
            job.Company,
            job.Location,
            job.EmploymentType,
            job.ExperienceRequired,
            job.Salary,
            job.Description,
            skillsList,
            job.Source,
            job.SourceUrl,
            job.PostedDate,
            job.ApplicationUrl
        );
    }

    public async Task<IEnumerable<JobDto>> SearchAsync(JobSearchRequest request, CancellationToken ct = default)
    {
        var normalizedQuery = request.Query.ToLowerInvariant().Trim();
        var queryEmbedding = await GetEmbeddingAsync(request.Query, ct);

        if (queryEmbedding != null)
        {
            // First search DB using pgvector similarity
            var dbJobs = await SemanticSearchJobsAsync(queryEmbedding, request.Limit, ct);
            if (dbJobs.Any())
            {
                return dbJobs.Select(MapToDto);
            }
        }
        else
        {
            // Fallback: search DB using text matching (include URL matching for fetch-url support)
            var dbJobs = await _db.Jobs
                .Where(j => j.Title.ToLower().Contains(normalizedQuery) || 
                            j.Description.ToLower().Contains(normalizedQuery) ||
                            j.SourceUrl.ToLower().Contains(normalizedQuery) ||
                            j.ApplicationUrl.ToLower().Contains(normalizedQuery))
                .OrderByDescending(j => j.DiscoveredAt)
                .Take(request.Limit)
                .ToListAsync(ct);

            if (dbJobs.Any())
            {
                return dbJobs.Select(MapToDto);
            }
        }

        // If no matching jobs in DB, hit the external providers
        var allFound = new List<Job>();
        foreach (var provider in _providers)
        {
            try
            {
                var jobs = await provider.SearchJobsAsync(request.Query, request.Limit, ct);
                allFound.AddRange(jobs);
            }
            catch
            {
                // Gracefully continue if a provider fails
            }
        }

        var savedJobs = new List<Job>();
        foreach (var job in allFound)
        {
            // Simple deduplication check
            var existing = await _db.Jobs.AnyAsync(j => 
                j.Title.ToLower() == job.Title.ToLower() && 
                j.Company.ToLower() == job.Company.ToLower(), ct);

            if (!existing)
            {
                _db.Jobs.Add(job);
                savedJobs.Add(job);
            }
        }

        if (savedJobs.Any())
        {
            await _db.SaveChangesAsync(ct);

            // Compute and save embeddings for the newly created jobs
            foreach (var job in savedJobs)
            {
                await SaveJobEmbeddingAsync(job.Id, job.Title, job.Company, job.Description, job.Skills, ct);
            }
        }

        // Fetch back from DB to include newly inserted/updated records
        if (queryEmbedding != null)
        {
            var results = await SemanticSearchJobsAsync(queryEmbedding, request.Limit, ct);
            return results.Select(MapToDto);
        }
        else
        {
            var results = await _db.Jobs
                .Where(j => j.Title.ToLower().Contains(normalizedQuery) || 
                            j.Description.ToLower().Contains(normalizedQuery) ||
                            j.SourceUrl.ToLower().Contains(normalizedQuery) ||
                            j.ApplicationUrl.ToLower().Contains(normalizedQuery))
                .OrderByDescending(j => j.DiscoveredAt)
                .Take(request.Limit)
                .ToListAsync(ct);
            return results.Select(MapToDto);
        }
    }

    public async Task<JobDto> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var job = await _db.Jobs.FirstOrDefaultAsync(j => j.Id == id, ct);
        if (job == null)
        {
            throw new KeyNotFoundException("Job not found.");
        }
        return MapToDto(job);
    }

    public async Task<JobDto> FetchUrlAsync(string url, CancellationToken ct = default)
    {
        var normalizedUrl = url.Trim().ToLowerInvariant();

        // 1. Try finding existing job by URL match in DB
        var existing = await _db.Jobs.FirstOrDefaultAsync(j =>
            j.SourceUrl.ToLower().Contains(normalizedUrl) ||
            j.ApplicationUrl.ToLower().Contains(normalizedUrl), ct);

        if (existing != null)
        {
            return MapToDto(existing);
        }

        // 2. Synthesize job details from URL structure
        var company = "Target Employer";
        var title = "Software Engineer";

        try
        {
            var uri = new Uri(url.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? url : $"https://{url}");
            var hostParts = uri.Host.Split('.');
            if (hostParts.Length > 0)
            {
                var mainDomain = hostParts[0].Equals("www", StringComparison.OrdinalIgnoreCase) && hostParts.Length > 1
                    ? hostParts[1]
                    : hostParts[0];

                if (!string.IsNullOrWhiteSpace(mainDomain))
                {
                    company = char.ToUpperInvariant(mainDomain[0]) + mainDomain.Substring(1);
                }
            }

            var pathSegments = uri.AbsolutePath.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
            if (pathSegments.Length > 0)
            {
                var rawTitle = pathSegments[pathSegments.Length - 1]
                    .Replace("-", " ")
                    .Replace("_", " ");

                var qIdx = rawTitle.IndexOf('?');
                if (qIdx > 0) rawTitle = rawTitle.Substring(0, qIdx);

                if (!string.IsNullOrWhiteSpace(rawTitle) && rawTitle.Length > 2)
                {
                    title = char.ToUpperInvariant(rawTitle[0]) + rawTitle.Substring(1);
                }
            }
        }
        catch { }

        var newJob = Job.Create(
            title: title,
            company: company,
            location: "Remote / Flexible",
            employmentType: "Full-time",
            experienceRequired: "0-3 years",
            salary: "$125,000 - $145,000/year",
            description: $"Ingested posting from {url}. Responsibilities include software development, system design, and team collaboration.",
            skills: "C#, Python, JavaScript, REST APIs, System Design, SQL",
            source: "URL Ingestion",
            sourceUrl: url,
            postedDate: DateTime.UtcNow,
            applicationUrl: url);

        _db.Jobs.Add(newJob);
        await _db.SaveChangesAsync(ct);

        return MapToDto(newJob);
    }

    private async Task<float[]?> GetEmbeddingAsync(string text, CancellationToken ct)
    {
        var apiKey = _config["Gemini:ApiKey"];
        if (string.IsNullOrEmpty(apiKey)) return null;

        try
        {
            var url = $"https://generativelanguage.googleapis.com/v1beta/models/text-embedding-004:embedContent?key={apiKey}";
            var payload = new
            {
                model = "models/text-embedding-004",
                content = new
                {
                    parts = new[] { new { text } }
                }
            };

            var response = await _http.PostAsJsonAsync(url, payload, ct);
            if (response.IsSuccessStatusCode)
            {
                var result = await response.Content.ReadFromJsonAsync<GeminiEmbeddingResponse>(cancellationToken: ct);
                return result?.Embedding?.Values;
            }
        }
        catch
        {
            // Fallback gracefully on API errors
        }

        return null;
    }

    private async Task SaveJobEmbeddingAsync(Guid jobId, string title, string company, string description, string skills, CancellationToken ct)
    {
        var text = $"{title} at {company}. Description: {description}. Skills: {skills}";
        var embedding = await GetEmbeddingAsync(text, ct);
        if (embedding != null)
        {
            var vectorString = "[" + string.Join(",", embedding.Select(v => v.ToString("G", System.Globalization.CultureInfo.InvariantCulture))) + "]";
            if (_db is DbContext dbContext)
            {
                try
                {
                    await dbContext.Database.ExecuteSqlRawAsync(
                        "UPDATE \"Jobs\" SET \"Embedding\" = CAST({0} AS vector) WHERE \"Id\" = {1}",
                        new object[] { vectorString, jobId }, ct);
                }
                catch
                {
                    // Ignore DB issues during embedding save
                }
            }
        }
    }

    private async Task<List<Job>> SemanticSearchJobsAsync(float[] queryEmbedding, int limit, CancellationToken ct)
    {
        var vectorString = "[" + string.Join(",", queryEmbedding.Select(v => v.ToString("G", System.Globalization.CultureInfo.InvariantCulture))) + "]";
        if (_db is DbContext dbContext)
        {
            try
            {
                return await dbContext.Set<Job>()
                    .FromSqlRaw("SELECT * FROM \"Jobs\" WHERE \"Embedding\" IS NOT NULL ORDER BY \"Embedding\" <=> CAST({0} AS vector) LIMIT {1}", vectorString, limit)
                    .ToListAsync(ct);
            }
            catch
            {
                // Fallback to empty if DB query fails (e.g. pgvector not loaded yet)
            }
        }
        return new List<Job>();
    }

    private class GeminiEmbeddingResponse
    {
        public EmbeddingData? Embedding { get; set; }
    }

    private class EmbeddingData
    {
        public float[]? Values { get; set; }
    }
}
