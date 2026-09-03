using System.Threading;
using System.Threading.Tasks;

namespace AiOrchestrator.Application;

public interface ISessionStateProvider
{
    Task<SessionState> GetStateAsync(string userId, string sessionId, CancellationToken ct = default);
    Task SaveStateAsync(SessionState state, CancellationToken ct = default);
}
