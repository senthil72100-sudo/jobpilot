using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace AiOrchestrator.Application;

public record LLMMessage(
    string Role,
    string Content,
    string? ToolName = null,
    string? ToolArgumentsJson = null,
    string? ToolResultJson = null,
    bool? ToolSuccess = null,
    DateTime? Timestamp = null,
    string? ToolCallId = null,
    string? ThoughtSignature = null
);

public record LLMToolCall(string Name, string ArgumentsJson, string? Id = null, string? ThoughtSignature = null);

public record LLMResponse(
    string Content,
    List<LLMToolCall>? ToolCalls = null
);

// Result of interpreting a free-form candidate answer to a targeted question.
public enum AnswerIntent
{
    ConfirmsExperience,   // "Yes, I used Docker for 1 year at ABC"
    RejectsExperience,    // "No, I haven't used Docker"
    AcademicOnly,         // "Only in a college project"
    Unclear
}

public record AnswerInterpretation(
    AnswerIntent Intent,
    string Skill,           // normalized skill name
    string Duration,        // e.g. "1 year"
    string Context          // e.g. "at ABC"
);

public interface ILLMProvider
{
    Task<LLMResponse> GenerateResponseAsync(
        IEnumerable<LLMMessage> history,
        string systemInstruction,
        object? toolsJson = null,
        SessionState? sessionState = null,
        CancellationToken ct = default);

    // Interpret a natural-language candidate answer in the context of a pending
    // requirement question. Deterministic fallback used when the LLM is unavailable.
    Task<AnswerInterpretation> InterpretAnswerAsync(
        string userMessage,
        SessionState? sessionState,
        CancellationToken ct = default);
}
