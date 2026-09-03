using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using ResumeService.Application.Services;

namespace ResumeService.Infrastructure.Services;

public class GeminiLlmService : ILlmService
{
    private readonly HttpClient _client;
    private readonly string _apiKey;
    private readonly string _model;

    public GeminiLlmService(HttpClient client, IConfiguration config)
    {
        _client = client;
        _apiKey = config["Gemini:ApiKey"] ?? string.Empty;
        _model = config["Gemini:Model"] ?? "gemini-3.6-flash";
    }

    public async Task<string> GenerateJsonAsync(string systemPrompt, string userPrompt, CancellationToken ct = default)
    {
        // Never fabricate data when the LLM is unavailable. Returning an empty string signals the
        // caller to fall back to deterministic, truth-based generation from the actual profile/job.
        if (string.IsNullOrWhiteSpace(_apiKey))
        {
            return string.Empty;
        }

        var url = $"https://generativelanguage.googleapis.com/v1beta/models/{_model}:generateContent?key={_apiKey}";

        var requestBody = new GeminiRequest
        {
            Contents = new()
            {
                new GeminiContent
                {
                    Role = "user",
                    Parts = new() { new GeminiPart { Text = userPrompt } }
                }
            },
            SystemInstruction = new GeminiSystemInstruction
            {
                Parts = new() { new GeminiPart { Text = systemPrompt } }
            },
            GenerationConfig = new GeminiGenerationConfig
            {
                ResponseMimeType = "application/json"
            }
        };

        var response = await _client.PostAsJsonAsync(url, requestBody, ct);
        if (!response.IsSuccessStatusCode)
        {
            var rawErr = await response.Content.ReadAsStringAsync(ct);
            if (response.StatusCode == System.Net.HttpStatusCode.TooManyRequests ||
                rawErr.Contains("RESOURCE_EXHAUSTED") ||
                rawErr.Contains("Quota exceeded") ||
                rawErr.Contains("Rate limit"))
            {
                // Fall back to deterministic truth-based generation in ResumeService.
                return string.Empty;
            }
            throw new Exception($"Gemini call failed: {response.ReasonPhrase}. Details: {rawErr}");
        }

        var geminiRes = await response.Content.ReadFromJsonAsync<GeminiResponse>(cancellationToken: ct);
        var text = geminiRes?.Candidates?.FirstOrDefault()?.Content?.Parts?.FirstOrDefault()?.Text ?? string.Empty;
        return string.IsNullOrWhiteSpace(text) ? string.Empty : text;
    }

    // Serialization Models
    private class GeminiRequest
    {
        [JsonPropertyName("contents")]
        public List<GeminiContent> Contents { get; set; } = new();

        [JsonPropertyName("systemInstruction")]
        public GeminiSystemInstruction? SystemInstruction { get; set; }

        [JsonPropertyName("generationConfig")]
        public GeminiGenerationConfig? GenerationConfig { get; set; }
    }

    private class GeminiContent
    {
        [JsonPropertyName("role")]
        public string Role { get; set; } = string.Empty;

        [JsonPropertyName("parts")]
        public List<GeminiPart> Parts { get; set; } = new();
    }

    private class GeminiPart
    {
        [JsonPropertyName("text")]
        public string Text { get; set; } = string.Empty;
    }

    private class GeminiSystemInstruction
    {
        [JsonPropertyName("parts")]
        public List<GeminiPart> Parts { get; set; } = new();
    }

    private class GeminiGenerationConfig
    {
        [JsonPropertyName("responseMimeType")]
        public string ResponseMimeType { get; set; } = "text/plain";
    }

    private class GeminiResponse
    {
        [JsonPropertyName("candidates")]
        public List<GeminiCandidate>? Candidates { get; set; }
    }

    private class GeminiCandidate
    {
        [JsonPropertyName("content")]
        public GeminiContent? Content { get; set; }
    }
}
