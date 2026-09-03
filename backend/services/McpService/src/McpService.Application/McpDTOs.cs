using System.Collections.Generic;
using System.Text.Json;

namespace McpService.Application;

public record ToolParameter(string Name, string Type, string Description, bool Required);

public record ToolDescriptor(
    string Name,
    string Description,
    List<ToolParameter> Parameters
);

public record ToolCallRequest(
    string ToolName,
    JsonElement Arguments,
    string? UserId = null
);

public record ToolCallResponse(
    bool Success,
    string Result,
    string? Error = null
);
