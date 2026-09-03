using Xunit;
using FluentAssertions;
using AiOrchestrator.Infrastructure;
using AiOrchestrator.Application;
using Microsoft.Extensions.Configuration;

namespace AiOrchestrator.Tests;

public class RedisStateProviderTests
{
    [Fact]
    public async Task RedisStateProvider_SavesAndRestoresStateWithHistory()
    {
        // Arrange
        IConfiguration config = new ConfigurationBuilder().Build();
        var provider = new RedisStateProvider(config);
        var userId = "usr_99";
        var sessionId = "sess_99";

        var initialState = await provider.GetStateAsync(userId, sessionId);
        initialState.UserId.Should().Be(userId);
        initialState.SessionId.Should().Be(sessionId);

        initialState.History.Add(new LLMMessage("user", "Find software developer jobs"));
        initialState.History.Add(new LLMMessage("assistant", "I found 5 jobs in your area."));
        initialState.WorkflowState = "WAITING_FOR_FINAL_APPROVAL";
        initialState.CurrentCampaignId = "camp_777";
        initialState.PendingAction = "SUBMIT_CAMPAIGN";

        // Act
        await provider.SaveStateAsync(initialState);
        var restoredState = await provider.GetStateAsync(userId, sessionId);

        // Assert
        restoredState.Should().NotBeNull();
        restoredState.History.Should().HaveCount(2);
        restoredState.History.First().Content.Should().Be("Find software developer jobs");
        restoredState.WorkflowState.Should().Be("WAITING_FOR_FINAL_APPROVAL");
        restoredState.CurrentCampaignId.Should().Be("camp_777");
        restoredState.PendingAction.Should().Be("SUBMIT_CAMPAIGN");
    }
}
