using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using AiOrchestrator.Application;

namespace AiOrchestrator.Api.Controllers;

[ApiController]
[Route("api/v1/chat")]
public class ChatController : ControllerBase
{
    private readonly IChatService _chatService;

    public ChatController(IChatService chatService)
    {
        _chatService = chatService;
    }

    [HttpPost("message")]
    public async Task<IActionResult> SendMessage([FromBody] ChatRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.SessionId))
        {
            return BadRequest(new { message = "SessionId is required." });
        }

        // Extract user context from Gateway if present
        var userId = Request.Headers["X-User-Id"].ToString();
        if (string.IsNullOrEmpty(userId))
        {
            userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
                  ?? User.FindFirst("sub")?.Value;
        }
        if (string.IsNullOrEmpty(userId))
        {
            // Never fall back to a shared fabricated user (multi-user isolation).
            return Unauthorized(new { message = "Unable to identify the authenticated user." });
        }

        try
        {
            var response = await _chatService.ProcessMessageAsync(userId, request, ct);
            return Ok(response);
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }

    [HttpGet("conversations/{sessionId}")]
    public async Task<IActionResult> GetConversation(string sessionId, [FromQuery] string conversationId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(sessionId) || string.IsNullOrWhiteSpace(conversationId))
        {
            return BadRequest(new { message = "SessionId and conversationId are required." });
        }

        var userId = Request.Headers["X-User-Id"].ToString();
        if (string.IsNullOrEmpty(userId))
        {
            userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
                  ?? User.FindFirst("sub")?.Value;
        }
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized(new { message = "Unable to identify the authenticated user." });
        }

        try
        {
            return Ok(await _chatService.GetConversationAsync(userId, sessionId, conversationId, ct));
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }
}
