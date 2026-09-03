using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using AiOrchestrator.Application;
using Microsoft.Extensions.Configuration;
using StackExchange.Redis;

namespace AiOrchestrator.Infrastructure;

public class RedisStateProvider : ISessionStateProvider
{
    private readonly IConnectionMultiplexer? _redis;
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> _fallbackDb = new();

    public RedisStateProvider(IConfiguration config)
    {
        var connStr = config["Redis:ConnectionString"] ?? config["REDIS_CONNECTION_STRING"] ?? "redis:6379,password=jobpilot_redis_pass";
        try
        {
            _redis = ConnectionMultiplexer.Connect(connStr);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[RedisStateProvider] Redis connection failed, falling back to in-memory: {ex.Message}");
        }
    }

    private string GetKey(string userId, string sessionId) => $"jobpilot:session:{userId}:{sessionId}";

    public async Task<SessionState> GetStateAsync(string userId, string sessionId, CancellationToken ct = default)
    {
        var key = GetKey(userId, sessionId);
        string? json = null;

        if (_redis != null)
        {
            try
            {
                var db = _redis.GetDatabase();
                json = await db.StringGetAsync(key);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[RedisStateProvider] Redis Get failed: {ex.Message}");
            }
        }

        if (json == null)
        {
            _fallbackDb.TryGetValue(key, out json);
        }

        if (!string.IsNullOrEmpty(json))
        {
            try
            {
                var state = JsonSerializer.Deserialize<SessionState>(json);
                if (state != null) return state;
            }
            catch { }
        }

        return new SessionState { UserId = userId, SessionId = sessionId };
    }

    public async Task SaveStateAsync(SessionState state, CancellationToken ct = default)
    {
        var key = GetKey(state.UserId, state.SessionId);
        state.LastUpdated = DateTime.UtcNow;
        var json = JsonSerializer.Serialize(state);

        _fallbackDb[key] = json;

        if (_redis != null)
        {
            try
            {
                var db = _redis.GetDatabase();
                await db.StringSetAsync(key, json, TimeSpan.FromDays(7));
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[RedisStateProvider] Redis Save failed: {ex.Message}");
            }
        }
    }
}
