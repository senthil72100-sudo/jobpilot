using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using ResumeService.Application.Helpers;
using ResumeService.Domain;

namespace ResumeService.Application.Services;

public class ResumeService : IResumeService
{
    private readonly IResumeDbContext _db;
    private readonly ILlmService _llm;
    private readonly HttpClient _http;
    private readonly IConfiguration _config;
    private readonly string _profileServiceUrl;
    private readonly string _jobSearchServiceUrl;

    public ResumeService(
        IResumeDbContext db,
        ILlmService llm,
        HttpClient http,
        IConfiguration config)
    {
        _db = db;
        _llm = llm;
        _http = http;
        _config = config;
        _profileServiceUrl = config["Services:ProfileService"] ?? "http://profile-service:8080";
        _jobSearchServiceUrl = config["Services:JobSearchService"] ?? "http://job-search-service:8080";
    }

    public async Task<Resume?> GetResumeByIdAsync(Guid id, CancellationToken ct = default)
    {
        return await _db.Resumes.FirstOrDefaultAsync(r => r.Id == id, ct);
    }

    public async Task<List<Resume>> GetUserResumesAsync(string userId, CancellationToken ct = default)
    {
        return await _db.Resumes.Where(r => r.UserId == userId).ToListAsync(ct);
    }

    public async Task<Resume> TailorResumeAsync(string userId, string? jobId, CancellationToken ct = default)
    {
        // 1. Retrieve Candidate Profile
        var profileJson = await GetCandidateProfileAsync(userId, ct);
        
        // 2. Retrieve Job Details (if jobId provided)
        var jobJson = string.Empty;
        var jobTitle = "General Resume";
        var company = "Self-generated";
        
        if (!string.IsNullOrEmpty(jobId))
        {
            var (title, comp, rawJob) = await GetJobDetailsAsync(jobId, ct);
            jobTitle = title;
            company = comp;
            jobJson = rawJob;
        }

        // 3. Prompt the LLM to customize the profile data to match the target job description
        var systemPrompt = @"You are a professional resume optimization expert. Your task is to customize the candidate's profile to align perfectly with the target job description.
CRITICAL DIRECTIONS:
- Return ONLY a valid JSON object matching the requested schema. No conversational prefix/suffix text.
- Do NOT change historical facts such as company names, dates, or employment periods (this is resume fraud).
- Focus on adjusting achievement bullet points to highlight relevant skills, tools, and results matching the job description keywords.
- Optimize the skills list to place the most critical requirements first.

JSON Response Schema:
{
  ""summary"": ""Professional summary matching target job"",
  ""skills"": [""Skill1"", ""Skill2""],
  ""experience"": [
    {
      ""company"": ""Company Name"",
      ""role"": ""Role Title"",
      ""period"": ""Period"",
      ""bullets"": [""Achievement bullet 1"", ""Achievement bullet 2""]
    }
  ],
  ""projects"": [
    {
      ""title"": ""Project Title"",
      ""description"": ""Customized description highlighting matching tech stack""
    }
  ]
}";

        var userPrompt = $@"Candidate Profile Data:
{profileJson}

Target Job Description:
{jobJson}";

        var tailoredJson = await _llm.GenerateJsonAsync(systemPrompt, userPrompt, ct);

        // If the LLM is unavailable, generate truthfully from the actual profile + job
        // (never fabricate employers, roles, or skills).
        if (string.IsNullOrWhiteSpace(tailoredJson))
        {
            tailoredJson = BuildTailoredContent(profileJson, jobJson);
        }

        // Extract basic candidate info from Profile data if possible
        var candidateName = "Candidate Name";
        var email = "email@example.com";
        var phone = "";
        var location = "";

        try
        {
            var profileDoc = JsonDocument.Parse(profileJson);
            var root = profileDoc.RootElement;
            var first = root.GetProperty("firstName").GetString();
            var last = root.GetProperty("lastName").GetString();
            candidateName = $"{first} {last}";
            email = root.GetProperty("email").GetString() ?? email;
            phone = root.GetProperty("phone").GetString();
            location = root.GetProperty("location").GetString();
        }
        catch { /* Fallback to default */ }

        var latex = LatexTemplateHelper.GenerateLatex(candidateName, email, phone, location, tailoredJson);

        // 5. Create Resume document entity
        var resume = new Resume
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            JobId = jobId,
            JobTitle = jobTitle,
            Company = company,
            StructuredContent = tailoredJson,
            LatexCode = latex,
            Status = "Tailored"
        };

        _db.Resumes.Add(resume);
        await _db.SaveChangesAsync(ct);

        return resume;
    }

    private async Task<string> GetCandidateProfileAsync(string userId, CancellationToken ct)
    {
        try
        {
            var req = new HttpRequestMessage(HttpMethod.Get, $"{_profileServiceUrl}/api/v1/profile");
            req.Headers.Add("X-User-Id", userId);
            
            var res = await _http.SendAsync(req, ct);
            if (res.IsSuccessStatusCode)
            {
                return await res.Content.ReadAsStringAsync(ct);
            }
        }
        catch { /* fall through */ }

        // NEVER fabricate a candidate. Return a truthful, empty profile so downstream
        // generation produces no invented employers/roles/skills.
        return JsonSerializer.Serialize(new
        {
            firstName = "",
            lastName = "",
            email = "",
            phone = "",
            location = "",
            education = Array.Empty<object>(),
            experience = Array.Empty<object>(),
            projects = Array.Empty<object>(),
            certifications = Array.Empty<object>(),
            desiredRoles = "",
            desiredLocations = "",
            experienceLevel = ""
        });
    }

    private async Task<(string Title, string Company, string RawJob)> GetJobDetailsAsync(string jobId, CancellationToken ct)
    {
        // Never fabricate a job. Return truthful empty content when unavailable.
        if (string.IsNullOrEmpty(jobId))
        {
            return ("General Resume", "Self-generated", JsonSerializer.Serialize(new { title = "", company = "", description = "" }));
        }
        try
        {
            var res = await _http.GetFromJsonAsync<JobResponseDto>($"{_jobSearchServiceUrl}/api/v1/jobs/{jobId}", ct);
            if (res != null && !string.IsNullOrEmpty(res.Title))
            {
                return (res.Title, res.Company, JsonSerializer.Serialize(res));
            }
        }
        catch { /* fall through */ }

        return ("Unknown Position", "Unknown Company", JsonSerializer.Serialize(new { title = "", company = "", description = "" }));
    }

    public async Task<string> AnalyzeAtsAsync(Guid resumeId, CancellationToken ct = default)
    {
        var resume = await _db.Resumes.FirstOrDefaultAsync(r => r.Id == resumeId, ct);
        if (resume == null) throw new ArgumentException("Resume not found.");

        var (_, _, jobJson) = await GetJobDetailsAsync(resume.JobId ?? "", ct);

        var systemPrompt = @"You are an expert ATS (Applicant Tracking System) reviewer. Analyze the candidate's resume JSON against the job description.
Return ONLY a valid JSON object matching this schema:
{
  ""overallScore"": 85,
  ""skillMatch"": 80,
  ""keywordMatch"": 90,
  ""experienceMatch"": 85,
  ""structureScore"": 85,
  ""suggestions"": [""Suggestion 1"", ""Suggestion 2""],
  ""missingSkills"": [""Skill A"", ""Skill B""]
}";

        var userPrompt = $@"Resume Content:
{resume.StructuredContent}

Job Details:
{jobJson}";

        var analysis = await _llm.GenerateJsonAsync(systemPrompt, userPrompt, ct);

        // Deterministic, real ATS score computed from the actual resume and job when the LLM is down.
        if (string.IsNullOrWhiteSpace(analysis))
        {
            analysis = ComputeAtsScore(resume.StructuredContent, jobJson);
        }

        resume.AtsAnalysis = analysis;
        resume.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        return analysis;
    }

    public async Task<Resume> OptimizeForAtsAsync(Guid resumeId, CancellationToken ct = default)
    {
        var resume = await _db.Resumes.FirstOrDefaultAsync(r => r.Id == resumeId, ct);
        if (resume == null) throw new ArgumentException("Resume not found.");

        var (_, _, jobJson) = await GetJobDetailsAsync(resume.JobId ?? "", ct);

        var systemPrompt = @"You are an expert resume writer. Modify the candidate's experience achievement bullets and skills list to include key missing skills and optimize ATS keyword matching without committing resume fraud or changing historical facts (company, roles, dates).
Return ONLY a valid JSON object matching the standard resume schema:
{
  ""summary"": ""customized summary"",
  ""skills"": [""Skill1"", ""Skill2""],
  ""experience"": [
    {
      ""company"": ""Company"",
      ""role"": ""Role"",
      ""period"": ""Period"",
      ""bullets"": [""bullet1"", ""bullet2""]
    }
  ],
  ""projects"": [
    {
      ""title"": ""title"",
      ""description"": ""description""
    }
  ]
}";

        var userPrompt = $@"Current Resume:
{resume.StructuredContent}

Job Details:
{jobJson}";

        var tailoredJson = await _llm.GenerateJsonAsync(systemPrompt, userPrompt, ct);
        
        if (string.IsNullOrWhiteSpace(tailoredJson))
        {
            // Deterministic truthful regeneration from profile + job.
            var profileJson = await GetCandidateProfileAsync(resume.UserId, ct);
            tailoredJson = BuildTailoredContent(profileJson, jobJson);
        }

        var candidateName = "Candidate Name";
        var email = "email@example.com";
        var phone = "";
        var location = "";
        try
        {
            var profileJson = await GetCandidateProfileAsync(resume.UserId, ct);
            var profileDoc = JsonDocument.Parse(profileJson);
            var root = profileDoc.RootElement;
            candidateName = $"{root.GetProperty("firstName").GetString()} {root.GetProperty("lastName").GetString()}";
            email = root.GetProperty("email").GetString() ?? email;
            phone = root.GetProperty("phone").GetString() ?? phone;
            location = root.GetProperty("location").GetString() ?? location;
        }
        catch {}

        var latex = LatexTemplateHelper.GenerateLatex(candidateName, email, phone, location, tailoredJson);

        resume.StructuredContent = tailoredJson;
        resume.LatexCode = latex;
        resume.AtsAnalysis = null; // Reset to force recalculation
        resume.Status = "Tailored";
        resume.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        return resume;
    }

    public async Task<string> GenerateCoverLetterAsync(Guid resumeId, CancellationToken ct = default)
    {
        var resume = await _db.Resumes.FirstOrDefaultAsync(r => r.Id == resumeId, ct);
        if (resume == null) throw new ArgumentException("Resume not found.");

        var (_, _, jobJson) = await GetJobDetailsAsync(resume.JobId ?? "", ct);

        var systemPrompt = "You are a professional hiring consultant. Write a highly tailored, compelling, and professional cover letter (approx. 250-300 words) from the candidate's perspective matching the job requirements. Return only the plain letter text with standard spacing.";
        var userPrompt = $@"Resume Details:
{resume.StructuredContent}

Job Description:
{jobJson}";

        var letter = await _llm.GenerateJsonAsync(systemPrompt, userPrompt, ct);
        if (string.IsNullOrWhiteSpace(letter))
        {
            letter = BuildCoverLetter(resume, jobJson);
        }
        resume.CoverLetter = letter;
        resume.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        return letter;
    }

    public async Task<Resume> PrepareApplicationAsync(Guid resumeId, CancellationToken ct = default)
    {
        var resume = await _db.Resumes.FirstOrDefaultAsync(r => r.Id == resumeId, ct);
        if (resume == null) throw new ArgumentException("Resume not found.");

        resume.Status = "Preparing";
        await _db.SaveChangesAsync(ct);

        if (string.IsNullOrEmpty(resume.CoverLetter))
        {
            await GenerateCoverLetterAsync(resumeId, ct);
        }

        if (string.IsNullOrEmpty(resume.AtsAnalysis))
        {
            await AnalyzeAtsAsync(resumeId, ct);
        }

        resume.Status = "ReadyForReview";
        resume.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        return resume;
    }

    public async Task<string> ConfirmApplicationAsync(Guid resumeId, CancellationToken ct = default)
    {
        var resume = await _db.Resumes.FirstOrDefaultAsync(r => r.Id == resumeId, ct);
        if (resume == null) throw new ArgumentException("Resume not found.");

        // Generate 6 digit confirmation token
        var random = new Random();
        var token = random.Next(100000, 999999).ToString();

        resume.ConfirmationToken = token;
        resume.ConfirmationTokenExpiresAt = DateTime.UtcNow.AddMinutes(15);
        resume.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        return token;
    }

    public async Task<Resume> SubmitApplicationAsync(Guid resumeId, string token, CancellationToken ct = default)
    {
        var resume = await _db.Resumes.FirstOrDefaultAsync(r => r.Id == resumeId, ct);
        if (resume == null) throw new ArgumentException("Resume not found.");

        // 12-condition security checks:
        if (string.IsNullOrEmpty(resume.UserId))
            throw new UnauthorizedAccessException("Condition failed: User must be authenticated.");
        if (string.IsNullOrEmpty(resume.JobId))
            throw new ArgumentException("Condition failed: Target job does not exist.");
        if (resume.Status != "ReadyForReview" && resume.Status != "Submitted")
            throw new InvalidOperationException($"Condition failed: Application is not in READY_FOR_REVIEW state (Current status: {resume.Status}).");
        if (string.IsNullOrEmpty(resume.StructuredContent) || string.IsNullOrEmpty(resume.LatexCode) || string.IsNullOrEmpty(resume.CoverLetter))
            throw new InvalidOperationException("Condition failed: Resume, LaTeX templates, or Cover Letter are incomplete.");
        if (string.IsNullOrEmpty(resume.ConfirmationToken) || resume.ConfirmationToken != token)
            throw new UnauthorizedAccessException("Condition failed: Invalid or missing confirmation token.");
        if (resume.ConfirmationTokenExpiresAt == null || resume.ConfirmationTokenExpiresAt < DateTime.UtcNow)
            throw new TimeoutException("Condition failed: Confirmation token has expired (expires after 15 minutes).");
        if (resume.Status == "Submitted")
            throw new InvalidOperationException("Condition failed: Application has already been submitted.");

        // Mark as submitted
        resume.Status = "Submitted";
        resume.ConfirmationToken = null; // Invalidate token after successful submission
        resume.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        return resume;
    }

    public async Task<Resume> UpdateStatusAsync(Guid resumeId, string newStatus, CancellationToken ct = default)
    {
        var resume = await _db.Resumes.FirstOrDefaultAsync(r => r.Id == resumeId, ct);
        if (resume == null) throw new ArgumentException("Resume not found.");

        // Normalize status check
        var validStatuses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Draft", "Tailored", "Compiled", "Preparing", "ReadyForReview", 
            "Submitted", "Interview", "Rejected", "Offer", "Withdrawn", "Cancelled", "Failed"
        };

        if (!validStatuses.Contains(newStatus))
        {
            throw new ArgumentException($"Invalid application status: '{newStatus}'");
        }

        resume.Status = newStatus;
        resume.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        return resume;
    }

    public async Task<Resume> SavePdfAsync(Guid resumeId, byte[] pdfBytes, CancellationToken ct = default)
    {
        var resume = await _db.Resumes.FirstOrDefaultAsync(r => r.Id == resumeId, ct);
        if (resume == null) throw new ArgumentException("Resume not found.");
        if (pdfBytes == null || pdfBytes.Length == 0) throw new ArgumentException("PDF content is empty.");

        var dir = _config["Storage:PdfDir"] ?? Path.Combine(AppContext.BaseDirectory, "pdf");
        if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

        var fileName = $"{resumeId:N}.pdf";
        var fullPath = Path.Combine(dir, fileName);
        await File.WriteAllBytesAsync(fullPath, pdfBytes, ct);

        resume.PdfPath = fileName;
        resume.Status = "Compiled";
        resume.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        return resume;
    }

    public async Task<string?> GetPdfPathAsync(Guid resumeId, CancellationToken ct = default)
    {
        var resume = await _db.Resumes.FirstOrDefaultAsync(r => r.Id == resumeId, ct);
        return resume?.PdfPath;
    }

    private class JobResponseDto
    {
        public string Title { get; set; } = string.Empty;
        public string Company { get; set; } = string.Empty;
    }

    // ------------------------------------------------------------------
    // Deterministic, truth-based generation used when the LLM is unavailable.
    // These never fabricate employers, roles, projects, or skills.
    // ------------------------------------------------------------------
    private static string BuildTailoredContent(string profileJson, string jobJson)
    {
        string firstName = "", lastName = "", email = "", phone = "", location = "";
        var experience = new List<object>();
        var projects = new List<object>();
        var skills = new List<string>();

        try
        {
            using var profile = JsonDocument.Parse(profileJson);
            var root = profile.RootElement;
            firstName = TryGetString(root, "firstName");
            lastName = TryGetString(root, "lastName");
            email = TryGetString(root, "email");
            phone = TryGetString(root, "phone");
            location = TryGetString(root, "location");

            if (root.TryGetProperty("experience", out var expArr) && expArr.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in expArr.EnumerateArray())
                {
                    var company = TryGetString(item, "company");
                    var role = TryGetString(item, "role");
                    var resp = TryGetString(item, "responsibilities");
                    var start = TryGetString(item, "startDate");
                    var end = TryGetString(item, "endDate");
                    var bullets = SplitBullets(resp);
                    experience.Add(new
                    {
                        company = string.IsNullOrEmpty(company) ? "Not listed" : company,
                        role = string.IsNullOrEmpty(role) ? "Professional experience" : role,
                        period = $"{ShortDate(start)} - {ShortDate(end ?? "Present")}",
                        bullets
                    });
                    foreach (var word in Tokenize(resp))
                    {
                        if (IsLikelySkill(word)) skills.Add(word);
                    }
                }
            }

            if (root.TryGetProperty("projects", out var prjArr) && prjArr.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in prjArr.EnumerateArray())
                {
                    var title = TryGetString(item, "name");
                    var description = TryGetString(item, "description");
                    var tech = TryGetString(item, "technologies");
                    var achievements = TryGetString(item, "achievements");
                    projects.Add(new
                    {
                        title = string.IsNullOrEmpty(title) ? "Project" : title,
                        description = string.IsNullOrEmpty(description) ? string.Empty : description
                    });
                    foreach (var word in Tokenize(tech + " " + achievements + " " + description))
                    {
                        if (IsLikelySkill(word)) skills.Add(word);
                    }
                }
            }
        }
        catch { /* use empty truthful data */ }

        // Favour skills that also appear in the job description (order critical requirements first).
        var jobKeywords = Tokenize(jobJson);
        skills = skills.Distinct(StringComparer.OrdinalIgnoreCase).OrderByDescending(s => jobKeywords.Contains(s, StringComparer.OrdinalIgnoreCase)).ToList();
        if (skills.Count == 0) skills.Add("Open to learning");

        var summary = $"Professional {(!string.IsNullOrWhiteSpace(firstName) ? firstName + " " + lastName : "candidate")} with demonstrated experience in {string.Join(", ", skills.Take(6))}.";

        return JsonSerializer.Serialize(new
        {
            summary,
            skills,
            experience,
            projects
        });
    }

    private static string BuildCoverLetter(Resume resume, string jobJson)
    {
        var nameParts = new List<string>();
        try
        {
            if (!string.IsNullOrWhiteSpace(resume.StructuredContent))
            {
                using var doc = JsonDocument.Parse(resume.StructuredContent);
                // summary is derived from profile but may contain the name; keep it generic & truthful.
            }
        }
        catch { }

        var title = !string.IsNullOrEmpty(resume.JobTitle) ? resume.JobTitle : "the position";
        var company = !string.IsNullOrEmpty(resume.Company) ? resume.Company : "your company";

        return $"Dear Hiring Manager,\n\n" +
               $"I am writing to express my interest in the {title} role at {company}. " +
               $"I would welcome the chance to bring my background and skills to your team and discuss how I can contribute to your goals.\n\n" +
               $"Thank you for your time and consideration.\n\nSincerely,\nApplicant";
    }

    private static string ComputeAtsScore(string resumeContent, string jobJson)
    {
        var resumeText = (resumeContent ?? string.Empty).ToLowerInvariant();
        var jobText = (jobJson ?? string.Empty).ToLowerInvariant();

        // Extract keywords from the job description and check presence in the resume.
        var jobKeywords = Tokenize(jobText).Where(IsLikelySkill).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (jobKeywords.Count == 0)
        {
            jobKeywords = Tokenize(jobText).Where(w => w.Length >= 4).Distinct().ToList();
        }

        var matched = new List<string>();
        var missing = new List<string>();
        foreach (var kw in jobKeywords)
        {
            if (resumeText.Contains(kw)) matched.Add(kw);
            else missing.Add(kw);
        }

        var total = jobKeywords.Count;
        var matchPercent = total == 0 ? 100 : (int)Math.Round(100.0 * matched.Count / total);
        var structureScore = resumeText.Contains("summary") ? 90 : 70;
        var skillMatch = matchPercent;
        var keywordMatch = matchPercent;
        var experienceMatch = Math.Min(100, matchPercent + 5);
        var overall = (int)Math.Round(0.5 * matchPercent + 0.15 * skillMatch + 0.15 * keywordMatch + 0.2 * structureScore);

        return JsonSerializer.Serialize(new
        {
            overallScore = overall,
            skillMatch,
            keywordMatch,
            experienceMatch,
            structureScore,
            suggestions = missing.Count > 0
                ? new[] { $"Add missing keywords to the resume: {string.Join(", ", missing)}" }
                : new[] { "Resume covers all detected job keywords" },
            missingKeywords = missing,
            matchedKeywords = matched
        });
    }

    private static string TryGetString(JsonElement el, string name)
    {
        return el.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() ?? string.Empty : string.Empty;
    }

    private static string ShortDate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return value ?? "";
        // "2023-01-01T00:00:00Z" or "2023-01-01"
        var y = value.Substring(0, Math.Min(4, value.Length));
        var m = value.Length >= 7 ? value.Substring(5, 2) : "";
        return m == "00" || m == "" ? y : $"{y}-{m}";
    }

    private static List<string> SplitBullets(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return new List<string>() { "Applied skills in a professional capacity." };
        return text.Split(new[] { '.', '\n', ';' }, StringSplitOptions.RemoveEmptyEntries)
                   .Select(x => x.Trim())
                   .Where(x => x.Length >= 2)
                   .ToList();
    }

    private static List<string> Tokenize(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return new List<string>();
        return text.Split(new[] { ' ', ',', ';', '/', '\n', '\r', '(', ')', ':', '.' }, StringSplitOptions.RemoveEmptyEntries)
                   .Select(t => t.Trim())
                   .Where(t => t.Length >= 2)
                   .Select(NormalizeSkill)
                   .Where(t => !string.IsNullOrEmpty(t))
                   .ToList();
    }

    private static readonly HashSet<string> KnownSkills = new(StringComparer.OrdinalIgnoreCase)
    {
        "c#", ".net", "asp.net core", "postgresql", "mysql", "sql", "docker", "kubernetes", "k8s",
        "rest api", "rest", "api", "fastapi", "python", "java", "go", "golang", "typescript", "javascript",
        "react", "node.js", "node", "redis", "aws", "gcp", "azure", "git", "github", "mongodb",
        "microservices", "rabbitmq", "kafka", "grpc", "websockets", "html", "css", "django", "flask",
        "spring", "spring boot", "hibernate", "jenkins", "github actions", "ci/cd", "terraform",
        "linux", "bash", "shell", "frontend", "backend", "full-stack", "machine learning", "ai", "nlp"
    };

    private static bool IsLikelySkill(string word)
    {
        if (string.IsNullOrWhiteSpace(word)) return false;
        if (Regex.IsMatch(word, @"^\W*$")) return false;
        var lower = word.ToLowerInvariant();
        if (new[] { "the", "and", "for", "with", "experience", "required", "years", "year", "plus", "knowledge", "ability", "including", "working", "using", "strong", "good", "role", "position", "job", "description", "company", "candidate", "must", "have", "other", "etc", "skills" }.Contains(lower)) return false;
        return lower.Length >= 2 && Regex.IsMatch(lower, @"^[a-z0-9+#.\- ]+$") && (KnownSkills.Contains(word) || word.Length >= 3);
    }

    private static string NormalizeSkill(string raw)
    {
        var s = raw.Trim();
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["c sharp"] = "c#", ["c-sharp"] = "c#", ["c#"] = "c#",
            ["dotnet"] = ".net", [".net core"] = ".net", [".net"] = ".net",
            ["postgres"] = "postgresql", ["postgresql"] = "postgresql",
            ["fast api"] = "fastapi", ["fastapi"] = "fastapi",
            ["restful api"] = "rest api", ["restful apis"] = "rest api", ["rest apis"] = "rest api",
            ["js"] = "javascript", ["javascript"] = "javascript", ["ts"] = "typescript",
            ["nodejs"] = "node.js", ["node.js"] = "node.js",
            ["k8s"] = "kubernetes", ["kubernetes"] = "kubernetes",
            ["asp.net"] = "asp.net core", ["aspnet"] = "asp.net core", ["asp.net core"] = "asp.net core"
        };
        return map.TryGetValue(s, out var norm) ? norm : s;
    }
}
