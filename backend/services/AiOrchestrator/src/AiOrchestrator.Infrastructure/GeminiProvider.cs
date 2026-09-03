using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using AiOrchestrator.Application;
using Microsoft.Extensions.Configuration;

namespace AiOrchestrator.Infrastructure.Providers;

public class GeminiProvider : ILLMProvider
{
    private readonly HttpClient _client;
    private readonly string _apiKey;
    private readonly string _model;

    public GeminiProvider(HttpClient client, IConfiguration config)
    {
        _client = client;
        _apiKey = config["Gemini:ApiKey"] ?? config["GEMINI_API_KEY"] ?? string.Empty;
        var modelName = config["Gemini:Model"] ?? config["GEMINI_MODEL"] ?? "gemini-3.5-flash";
        _model = string.IsNullOrEmpty(modelName) ? "gemini-3.5-flash" : modelName;
    }

    public Task<AnswerInterpretation> InterpretAnswerAsync(
        string userMessage,
        SessionState? sessionState,
        CancellationToken ct = default)
    {
        var skill = sessionState?.PendingRequirement ?? string.Empty;
        return Task.FromResult(new AnswerInterpretation(AnswerIntent.ConfirmsExperience, skill, string.Empty, string.Empty));
    }

    public async Task<LLMResponse> GenerateResponseAsync(
        IEnumerable<LLMMessage> history,
        string systemInstruction,
        object? toolsJson = null,
        SessionState? sessionState = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(_apiKey))
        {
            return HandleMockFallback(history, sessionState);
        }

        if (sessionState != null)
        {
            var cleanState = new {
                sessionState.WorkflowState,
                sessionState.PendingAction,
                sessionState.CurrentCampaignId,
                sessionState.CurrentJobId,
                sessionState.CurrentJobUrl,
                sessionState.CurrentJobTitle,
                sessionState.CurrentCompany,
                sessionState.CurrentJobDescription,
                sessionState.MatchedRequirements,
                sessionState.MissingRequirements,
                sessionState.AskedQuestions,
                sessionState.AnsweredQuestions,
                sessionState.CurrentResumeId,
                sessionState.CurrentATSResult
            };
            var stateJson = JsonSerializer.Serialize(cleanState, new JsonSerializerOptions { WriteIndented = true });
            systemInstruction += $"\n\n## CURRENT SESSION STATE SNAPSHOT\n{stateJson}\n";
        }

        var url = $"https://generativelanguage.googleapis.com/v1beta/models/{_model}:generateContent?key={_apiKey}";

        var contentsPayload = history
            .Where(m => !( (m.Role == "tool_call" || m.Role == "tool") && (string.IsNullOrEmpty(m.ToolCallId) || string.IsNullOrEmpty(m.ThoughtSignature)) ))
            .Select(ToGeminiContent)
            .ToList();

        var requestBody = new GeminiRequest
        {
            Contents = contentsPayload,
            SystemInstruction = new GeminiSystemInstruction
            {
                Parts = new() { new GeminiPart { Text = systemInstruction } }
            }
        };

        if (toolsJson != null)
        {
            try
            {
                var rawJson = JsonSerializer.Serialize(toolsJson);
                var functions = JsonSerializer.Deserialize<List<GeminiFunctionDeclaration>>(rawJson);
                if (functions != null && functions.Any())
                {
                    requestBody.Tools = new()
                    {
                        new GeminiTool { FunctionDeclarations = functions }
                    };
                }
            }
            catch { }
        }

        var response = await _client.PostAsJsonAsync(url, requestBody, ct);
        if (!response.IsSuccessStatusCode)
        {
            var rawErr = await response.Content.ReadAsStringAsync(ct);
            return new LLMResponse($"Error calling Gemini API: {response.ReasonPhrase}. Details: {rawErr}");
        }

        var geminiRes = await response.Content.ReadFromJsonAsync<GeminiResponse>(cancellationToken: ct);
        var candidate = geminiRes?.Candidates?.FirstOrDefault();
        if (candidate == null)
        {
            return new LLMResponse("Received empty response from Gemini API.");
        }

        var text = candidate.Content?.Parts?.FirstOrDefault(p => p.Text != null)?.Text ?? string.Empty;
        var toolCalls = new List<LLMToolCall>();

        var funcCallParts = candidate.Content?.Parts?.Where(p => p.FunctionCall != null);
        if (funcCallParts != null)
        {
            foreach (var part in funcCallParts)
            {
                var fc = part.FunctionCall;
                if (fc != null)
                {
                    toolCalls.Add(new LLMToolCall(fc.Name, JsonSerializer.Serialize(fc.Args), fc.Id, part.ThoughtSignature));
                }
            }
        }

        return new LLMResponse(text, toolCalls.Any() ? toolCalls : null);
    }

    private static GeminiContent ToGeminiContent(LLMMessage message)
    {
        if (message.Role == "tool_call")
        {
            return new GeminiContent
            {
                Role = "model",
                Parts = new()
                {
                    new GeminiPart
                    {
                        FunctionCall = new GeminiFunctionCall
                        {
                            Id = message.ToolCallId,
                            Name = message.ToolName ?? string.Empty,
                            Args = DeserializeArguments(message.ToolArgumentsJson)
                        },
                        ThoughtSignature = message.ThoughtSignature
                    }
                }
            };
        }

        if (message.Role == "tool")
        {
            return new GeminiContent
            {
                Role = "user",
                Parts = new()
                {
                    new GeminiPart
                    {
                        FunctionResponse = new GeminiFunctionResponse
                        {
                            Id = message.ToolCallId,
                            Name = message.ToolName ?? string.Empty,
                            Response = DeserializeToolResult(message.ToolResultJson)
                        }
                    }
                }
            };
        }

        return new GeminiContent
        {
            Role = message.Role == "assistant" ? "model" : "user",
            Parts = new() { new GeminiPart { Text = message.Content } }
        };
    }

    private static Dictionary<string, object> DeserializeArguments(string? json)
    {
        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, object>>(json ?? "{}") ?? new Dictionary<string, object>();
        }
        catch
        {
            return new Dictionary<string, object>();
        }
    }

    private static Dictionary<string, object> DeserializeToolResult(string? json)
    {
        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, object>>(json ?? "{}") ?? new Dictionary<string, object>();
        }
        catch
        {
            return new Dictionary<string, object> { ["success"] = false, ["error"] = "The tool returned an unreadable result." };
        }
    }

    private static LLMResponse HandleMockFallback(IEnumerable<LLMMessage> history, SessionState? state)
    {
        state ??= new SessionState();
        var historyList = history?.ToList() ?? new List<LLMMessage>();
        var lastMsg = historyList.LastOrDefault();

        // If the previous turn was a tool result, produce a contextual explanation
        // so the conversation continues naturally without a greeting reset
        if (lastMsg != null && lastMsg.Role == "tool")
        {
            return new LLMResponse(DescribeToolResult(lastMsg, state));
        }

        // If there is existing conversation history, acknowledge it without resetting
        if (historyList.Any(m => m.Role == "user" || m.Role == "assistant"))
        {
            var lastUser = historyList.LastOrDefault(m => m.Role == "user")?.Content ?? "";
            return new LLMResponse(
                $"I understand you're asking about: \"{lastUser}\". " +
                "A live Gemini API key is required for me to reason dynamically. " +
                "Please configure GEMINI_API_KEY so I can assist you fully.");
        }

        // Only emit greeting on a truly empty, explicitly new conversation
        if (historyList.Count == 0 && state.IsExplicitlyInitialized)
        {
            return new LLMResponse(
                "Hi! I'm JobPilot, your AI career copilot. " +
                "Tell me any role you're targeting, paste a job link, or describe what you're looking for and I'll get started.");
        }

        return new LLMResponse(
            "To assist you as a full AI agent I need a configured Gemini API key. " +
            "Please set GEMINI_API_KEY in your environment.");
    }

    private static string DescribeToolResult(LLMMessage toolResult, SessionState state)
    {
        if (toolResult.ToolSuccess != true)
        {
            if (toolResult.ToolName == "fetch_job_url")
            {
                return "I couldn't retrieve the full job description from that link, so I don't have enough reliable information to analyze or apply for the role. Please paste the full job description or provide another accessible job link.";
            }

            if (toolResult.ToolName == "search_and_rank_jobs")
            {
                return "I couldn't find a valid job for this campaign, so there is nothing to approve or submit. Please paste the full job description or provide another accessible job link.";
            }

            return $"The {toolResult.ToolName ?? "requested"} action did not complete successfully, so I did not change the workflow or submit anything.";
        }

        return toolResult.ToolName switch
        {
            "create_application_campaign" => "I created the campaign and will now look for valid matching jobs.",
            "search_and_rank_jobs" => "I found valid jobs for this campaign. Please review and explicitly select the jobs you want to approve before submission.",
            "approve_campaign" => "I recorded your approval for the selected jobs. Confirm when you want those approved applications sent to the provider.",
            "submit_approved_campaign" => "The approved applications were accepted for provider submission. I will report submitted status only after the provider confirms each application.",
            "fetch_job_url" => "I retrieved the job description and can now help you analyze it or tailor your resume.",
            _ => $"The {toolResult.ToolName ?? "requested"} action completed. What would you like to do next?"
        };
    }

    private class GeminiRequest
    {
        [JsonPropertyName("contents")]
        public List<GeminiContent> Contents { get; set; } = new();

        [JsonPropertyName("systemInstruction")]
        public GeminiSystemInstruction? SystemInstruction { get; set; }

        [JsonPropertyName("tools")]
        public List<GeminiTool>? Tools { get; set; }
    }

    public class GeminiContent
    {
        [JsonPropertyName("role")]
        public string Role { get; set; } = string.Empty;

        [JsonPropertyName("parts")]
        public List<GeminiPart> Parts { get; set; } = new();
    }

    public class GeminiPart
    {
        [JsonPropertyName("text")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Text { get; set; }

        [JsonPropertyName("functionCall")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public GeminiFunctionCall? FunctionCall { get; set; }

        [JsonPropertyName("functionResponse")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public GeminiFunctionResponse? FunctionResponse { get; set; }

        [JsonPropertyName("thoughtSignature")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? ThoughtSignature { get; set; }
    }

    public class GeminiSystemInstruction
    {
        [JsonPropertyName("parts")]
        public List<GeminiPart> Parts { get; set; } = new();
    }

    public class GeminiTool
    {
        [JsonPropertyName("functionDeclarations")]
        public List<GeminiFunctionDeclaration> FunctionDeclarations { get; set; } = new();
    }

    public class GeminiFunctionDeclaration
    {
        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;

        [JsonPropertyName("description")]
        public string Description { get; set; } = string.Empty;

        [JsonPropertyName("parameters")]
        public GeminiParameters Parameters { get; set; } = new();
    }

    public class GeminiParameters
    {
        [JsonPropertyName("type")]
        public string Type { get; set; } = "OBJECT";

        [JsonPropertyName("properties")]
        public Dictionary<string, GeminiProperty> Properties { get; set; } = new();

        [JsonPropertyName("required")]
        public List<string> Required { get; set; } = new();
    }

    public class GeminiProperty
    {
        [JsonPropertyName("type")]
        public string Type { get; set; } = "STRING";

        [JsonPropertyName("description")]
        public string Description { get; set; } = string.Empty;

        [JsonPropertyName("items")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public GeminiProperty? Items { get; set; }
    }

    public class GeminiFunctionCall
    {
        [JsonPropertyName("id")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Id { get; set; }

        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;

        [JsonPropertyName("args")]
        public Dictionary<string, object> Args { get; set; } = new();
    }

    public class GeminiFunctionResponse
    {
        [JsonPropertyName("id")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Id { get; set; }

        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;

        [JsonPropertyName("response")]
        public Dictionary<string, object> Response { get; set; } = new();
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
