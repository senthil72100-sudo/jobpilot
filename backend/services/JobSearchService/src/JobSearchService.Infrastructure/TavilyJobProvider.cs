using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using JobSearchService.Application;
using JobSearchService.Domain;
using Microsoft.Extensions.Configuration;

namespace JobSearchService.Infrastructure.Providers;

public class TavilyJobProvider : IJobProvider
{
    public string SourceName => "Tavily";
    private readonly HttpClient _client;
    private readonly string _apiKey;

    public TavilyJobProvider(HttpClient client, IConfiguration config)
    {
        _client = client;
        _apiKey = config["Tavily:ApiKey"] ?? string.Empty;
    }

    public async Task<IEnumerable<Job>> SearchJobsAsync(string query, int limit = 10, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(_apiKey))
        {
            return Array.Empty<Job>();
        }

        var searchRequest = new TavilySearchRequest
        {
            ApiKey = _apiKey,
            Query = query,
            SearchDepth = "basic",
            MaxResults = limit
        };

        var response = await _client.PostAsJsonAsync("https://api.tavily.com/search", searchRequest, ct);
        if (!response.IsSuccessStatusCode)
        {
            return Array.Empty<Job>();
        }

        var searchResponse = await response.Content.ReadFromJsonAsync<TavilySearchResponse>(cancellationToken: ct);
        if (searchResponse?.Results == null)
        {
            return Array.Empty<Job>();
        }

        var jobs = new List<Job>();
        foreach (var result in searchResponse.Results)
        {
            // Simple extraction logic from Title and Content
            var title = ParseTitle(result.Title);
            var company = ParseCompany(result.Title);
            var description = result.Content;
            
            // Clean description and extract basic tags
            var skills = ExtractSkills(description);
            var location = ExtractLocation(description);

            jobs.Add(Job.Create(
                title,
                company,
                location,
                "Full-time",
                "Not specified",
                "Not specified",
                description,
                skills,
                "Tavily",
                result.Url,
                DateTime.UtcNow,
                result.Url
            ));
        }

        return jobs;
    }

    private static string ParseTitle(string title)
    {
        // "Software Engineer at Google - Careers" -> "Software Engineer"
        var match = Regex.Match(title, @"^(.*?)\s+(?:at|hiring|job)\s+", RegexOptions.IgnoreCase);
        if (match.Success)
        {
            return match.Groups[1].Value.Trim();
        }
        return title.Split('-')[0].Trim();
    }

    private static string ParseCompany(string title)
    {
        // "Software Engineer at Google - Careers" -> "Google"
        var match = Regex.Match(title, @"\s+at\s+([^-|]+)", RegexOptions.IgnoreCase);
        if (match.Success)
        {
            return match.Groups[1].Value.Trim();
        }
        return "Unknown Company";
    }

    private static string ExtractSkills(string text)
    {
        var found = new List<string>();
        string[] commonSkills = { "python", "javascript", "typescript", "java", "c#", "fastapi", "django", "spring", "react", "angular", "vue", "docker", "kubernetes", "aws", "azure", "gcp", "postgresql", "mysql", "redis", "mongodb" };

        foreach (var skill in commonSkills)
        {
            if (Regex.IsMatch(text, $@"\b{Regex.Escape(skill)}\b", RegexOptions.IgnoreCase))
            {
                found.Add(char.ToUpper(skill[0]) + skill.Substring(1));
            }
        }

        return string.Join(", ", found);
    }

    private static string ExtractLocation(string text)
    {
        if (Regex.IsMatch(text, @"\bremote\b", RegexOptions.IgnoreCase))
        {
            return "Remote";
        }
        if (Regex.IsMatch(text, @"\bhybrid\b", RegexOptions.IgnoreCase))
        {
            return "Hybrid";
        }
        return "Onsite";
    }

    private class TavilySearchRequest
    {
        [JsonPropertyName("api_key")]
        public string ApiKey { get; set; } = string.Empty;

        [JsonPropertyName("query")]
        public string Query { get; set; } = string.Empty;

        [JsonPropertyName("search_depth")]
        public string SearchDepth { get; set; } = "basic";

        [JsonPropertyName("max_results")]
        public int MaxResults { get; set; } = 5;
    }

    private class TavilySearchResponse
    {
        [JsonPropertyName("results")]
        public List<TavilyResult>? Results { get; set; }
    }

    private class TavilyResult
    {
        [JsonPropertyName("title")]
        public string Title { get; set; } = string.Empty;

        [JsonPropertyName("url")]
        public string Url { get; set; } = string.Empty;

        [JsonPropertyName("content")]
        public string Content { get; set; } = string.Empty;
    }
}
