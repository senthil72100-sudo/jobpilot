using System.Threading;
using System.Threading.Tasks;

namespace AiOrchestrator.Application;

public interface IChatService
{
    Task<ChatResponse> ProcessMessageAsync(string userId, ChatRequest request, CancellationToken ct = default);
    Task<ConversationHistoryResponse> GetConversationAsync(string userId, string sessionId, string conversationId, CancellationToken ct = default);
}
