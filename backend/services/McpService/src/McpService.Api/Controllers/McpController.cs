using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using McpService.Application;

namespace McpService.Api.Controllers;

[ApiController]
[Route("api/v1/mcp")]
public class McpController : ControllerBase
{
    private readonly IMcpService _mcpService;

    public McpController(IMcpService mcpService)
    {
        _mcpService = mcpService;
    }

    [HttpGet("tools")]
    public IActionResult GetTools()
    {
        var tools = _mcpService.GetTools();
        return Ok(tools);
    }

    [HttpPost("tools/call")]
    public async Task<IActionResult> CallTool([FromBody] ToolCallRequest request, CancellationToken ct)
    {
        // Extract user context from Gateway if present
        var userId = Request.Headers["X-User-Id"].ToString();
        var requestWithUser = request with { UserId = string.IsNullOrEmpty(userId) ? request.UserId : userId };

        var result = await _mcpService.CallToolAsync(requestWithUser, ct);
        if (!result.Success)
        {
            return BadRequest(result);
        }
        return Ok(result);
    }
}
