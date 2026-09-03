using System;
using System.Collections.Generic;

namespace AiOrchestrator.Application;

public record ChatMessageDto(
    string Role, // "user" or "assistant"
    string Content,
    DateTime Timestamp,
    List<ToolRunDto>? ToolRuns = null,
    string ResponseType = "message", // "message", "question", "action", "approval_request", "result", "error"
    string? CampaignId = null,
    string? WorkflowStatus = null,
    bool RequiresUserInput = false,
    bool RequiresApproval = false,
    string? PendingAction = null,
    object? ApplicationPreview = null,
    object? Data = null
);


public record ToolRunDto(
    string ToolName,
    string Status, // "running", "completed", "failed"
    string Summary
);

public record ChatRequest(
    string Message,
    string SessionId,
    string? ConversationId = null,
    bool NewConversation = false
);

public record ChatResponse(
    string SessionId,
    ChatMessageDto Message,
    string? ConversationId = null
);

public record ConversationHistoryResponse(
    string SessionId,
    string ConversationId,
    List<ChatMessageDto> Messages,
    string? CampaignId,
    string WorkflowStatus
);
