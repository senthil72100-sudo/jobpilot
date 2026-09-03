using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace McpService.Application;

public interface IMcpService
{
    IEnumerable<ToolDescriptor> GetTools();
    Task<ToolCallResponse> CallToolAsync(ToolCallRequest request, CancellationToken ct = default);
}
