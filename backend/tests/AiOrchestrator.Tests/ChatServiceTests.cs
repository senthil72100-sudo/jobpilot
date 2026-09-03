using Xunit;
using Moq;
using FluentAssertions;
using AiOrchestrator.Application;
using Microsoft.Extensions.Configuration;
using System.Net;
using System.Text;

namespace AiOrchestrator.Tests;

public class ChatServiceTests
{
    private readonly Mock<ILLMProvider> _llmMock;
    private readonly Mock<ISessionStateProvider> _stateProviderMock;
    private readonly HttpClient _httpClient;
    private readonly ChatService _chatService;
    private readonly Dictionary<string, SessionState> _stateStore = new();

    public ChatServiceTests()
    {
        _llmMock = new Mock<ILLMProvider>();
        _stateProviderMock = new Mock<ISessionStateProvider>();
        _httpClient = new HttpClient(new ToolResponseHandler());

        _stateProviderMock.Setup(s => s.GetStateAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string u, string s, CancellationToken ct) =>
            {
                var key = $"{u}:{s}";
                if (!_stateStore.TryGetValue(key, out var state))
                {
                    state = new SessionState { UserId = u, SessionId = s };
                    _stateStore[key] = state;
                }
                return state;
            });

        _stateProviderMock.Setup(s => s.SaveStateAsync(It.IsAny<SessionState>(), It.IsAny<CancellationToken>()))
            .Returns((SessionState s, CancellationToken ct) =>
            {
                var key = $"{s.UserId}:{s.SessionId}";
                _stateStore[key] = s;
                return Task.CompletedTask;
            });

        var inMemoryConfig = new Dictionary<string, string?>
        {
            { "Services:McpService", "http://localhost:5000" }
        };
        IConfiguration config = new ConfigurationBuilder().AddInMemoryCollection(inMemoryConfig).Build();

        _chatService = new ChatService(_llmMock.Object, _httpClient, _stateProviderMock.Object, config);
    }

    [Fact]
    public async Task ProcessMessageAsync_SavesHistoryAndStateToProvider()
    {
        // Arrange
        var userId = "user123";
        var sessionId = "sess_001";
        var request = new ChatRequest("Find Python developer jobs", sessionId);

        _llmMock.Setup(x => x.GenerateResponseAsync(
            It.IsAny<List<LLMMessage>>(),
            It.IsAny<string>(),
            It.IsAny<object>(),
            It.IsAny<SessionState>(),
            It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LLMResponse("I can help with searching jobs.", null));

        // Act
        var response = await _chatService.ProcessMessageAsync(userId, request);

        // Assert
        response.Should().NotBeNull();
        response.SessionId.Should().Be(sessionId);

        var savedState = _stateStore[$"{userId}:{sessionId}"];
        savedState.Should().NotBeNull();
        savedState.History.Should().NotBeEmpty();
        savedState.History.Should().Contain(m => m.Content == "Find Python developer jobs");
    }

    [Fact]
    public async Task ProcessMessageAsync_AllowsChangingSubjectMidway()
    {
        // Arrange
        var userId = "user123";
        var sessionId = "sess_002";

        var state = new SessionState
        {
            UserId = userId,
            SessionId = sessionId,
            WorkflowState = "WAITING_FOR_FINAL_APPROVAL",
            CurrentCampaignId = "camp_100",
            PendingAction = "SUBMIT_CAMPAIGN"
        };
        _stateStore[$"{userId}:{sessionId}"] = state;

        var request = new ChatRequest("Before that, what salary does the third job offer?", sessionId);

        _llmMock.Setup(x => x.GenerateResponseAsync(
            It.IsAny<List<LLMMessage>>(),
            It.IsAny<string>(),
            It.IsAny<object>(),
            It.IsAny<SessionState>(),
            It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LLMResponse("The third job at TechCorp offers an estimated salary range of $130,000 - $150,000/year.", null));

        // Act
        var response = await _chatService.ProcessMessageAsync(userId, request);

        // Assert
        response.Should().NotBeNull();
        response.Message.Content.Should().Contain("$130,000");
    }

    [Fact]
    public async Task ProcessMessageAsync_PutsCampaignOnHoldWhenRequested()
    {
        // Arrange
        var userId = "user123";
        var sessionId = "sess_003";

        var state = new SessionState
        {
            UserId = userId,
            SessionId = sessionId,
            WorkflowState = "WAITING_FOR_FINAL_APPROVAL",
            CurrentCampaignId = "camp_100",
            PendingAction = "SUBMIT_CAMPAIGN"
        };
        _stateStore[$"{userId}:{sessionId}"] = state;

        var request = new ChatRequest("don't submit yet hold on", sessionId);

        _llmMock.SetupSequence(x => x.GenerateResponseAsync(
            It.IsAny<List<LLMMessage>>(),
            It.IsAny<string>(),
            It.IsAny<object>(),
            It.IsAny<SessionState>(),
            It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LLMResponse("Pausing campaign", new List<LLMToolCall> {
                new LLMToolCall("pause_campaign", "{\"campaignId\":\"camp_100\"}")
            }))
            .ReturnsAsync(new LLMResponse("Campaign is on hold.", null));

        // Act
        var response = await _chatService.ProcessMessageAsync(userId, request);

        // Assert
        response.Message.PendingAction.Should().Be("HOLD");
        response.Message.Content.Should().Contain("on hold");
    }

    [Fact]
    public async Task ProcessMessageAsync_ZeroJobsFound_PreventsApprovalAndSubmission()
    {
        // Arrange
        var userId = "user123";
        var sessionId = "sess_004";
        var request = new ChatRequest("Search jobs with zero matches", sessionId);

        _llmMock.SetupSequence(x => x.GenerateResponseAsync(
            It.IsAny<List<LLMMessage>>(),
            It.IsAny<string>(),
            It.IsAny<object>(),
            It.IsAny<SessionState>(),
            It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LLMResponse("Searching for jobs", new List<LLMToolCall> {
                new LLMToolCall("search_and_rank_jobs", "{\"campaignId\":\"c1\",\"query\":\"test\",\"count\":5}")
            }))
            .ReturnsAsync(new LLMResponse("No matching jobs were found for your search.", null));

        // Act
        var response = await _chatService.ProcessMessageAsync(userId, request);

        // Assert
        var savedState = _stateStore[$"{userId}:{sessionId}"];
        savedState.WorkflowState.Should().Be("FAILED_NO_JOBS");
        savedState.PendingAction.Should().BeEmpty();
        response.Message.RequiresApproval.Should().BeFalse();
        response.Message.Content.Should().NotContain("Hi! I'm JobPilot");
    }

    [Fact]
    public async Task ProcessMessageAsync_PreventsSubmissionWithoutApproval()
    {
        // Arrange
        var userId = "user123";
        var sessionId = "sess_005";
        var state = new SessionState
        {
            UserId = userId,
            SessionId = sessionId,
            WorkflowState = "WAITING_FOR_JOB",
            PendingAction = string.Empty
        };
        _stateStore[$"{userId}:{sessionId}"] = state;

        var request = new ChatRequest("Submit applications now", sessionId);

        _llmMock.SetupSequence(x => x.GenerateResponseAsync(
            It.IsAny<IEnumerable<LLMMessage>>(),
            It.IsAny<string>(),
            It.IsAny<object>(),
            It.IsAny<SessionState>(),
            It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LLMResponse("Submitting", new List<LLMToolCall> {
                new LLMToolCall("submit_approved_campaign", "{\"campaignId\":\"c1\"}")
            }))
            .ReturnsAsync(new LLMResponse("Campaign applications cannot be submitted until valid jobs are discovered and presented for explicit user approval.", null));

        // Act
        var response = await _chatService.ProcessMessageAsync(userId, request);

        // Assert
        var savedState = _stateStore[$"{userId}:{sessionId}"];
        savedState.WorkflowState.Should().NotBe("COMPLETED");
        savedState.WorkflowState.Should().NotBe("SUBMITTED");
        savedState.WorkflowState.Should().Be("SUBMISSION_FAILED");
        response.Message.RequiresApproval.Should().BeFalse();
    }

    [Fact]
    public async Task ProcessMessageAsync_FailedJobTool_PreservesConversationAndProvidesToolResultToFinalLlmTurn()
    {
        var userId = "user123";
        var sessionId = "sess_tool_failure";
        var conversationId = "conversation_tool_failure";

        _llmMock.SetupSequence(x => x.GenerateResponseAsync(
                It.IsAny<IEnumerable<LLMMessage>>(),
                It.IsAny<string>(),
                It.IsAny<object>(),
                It.IsAny<SessionState>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LLMResponse("Fetching the posting", new List<LLMToolCall>
            {
                new("fetch_job_url", "{\"url\":\"https://jobs.example.invalid/role\"}")
            }))
            .ReturnsAsync(new LLMResponse("I couldn't retrieve the full job description from that link, so I don't have a valid job to apply for yet. Please paste the full description or provide another accessible link."));

        var response = await _chatService.ProcessMessageAsync(
            userId,
            new ChatRequest("https://jobs.example.invalid/role", sessionId, conversationId, true));

        var savedState = _stateStore[$"{userId}:{sessionId}"];
        response.SessionId.Should().Be(sessionId);
        response.ConversationId.Should().Be(conversationId);
        response.Message.Content.Should().Contain("couldn't retrieve the full job description");
        response.Message.Content.Should().NotContain("Hi! I'm JobPilot");
        response.Message.Content.Should().NotContain("Submitted applications");
        savedState.ConversationId.Should().Be(conversationId);
        savedState.WorkflowState.Should().Be("FAILED_JOB_FETCH");
        savedState.SelectedJobIds.Should().BeEmpty();
        savedState.ApprovedJobIds.Should().BeEmpty();
        savedState.PendingAction.Should().BeEmpty();
        savedState.History.Should().Contain(message => message.Role == "tool_call" && message.ToolName == "fetch_job_url");
        savedState.History.Should().Contain(message => message.Role == "tool" && message.ToolSuccess == false);
        _llmMock.Invocations
            .Where(invocation => invocation.Method.Name == nameof(ILLMProvider.GenerateResponseAsync))
            .Select(invocation => (IEnumerable<LLMMessage>)invocation.Arguments[0])
            .Should().Contain(context => context.Any(message => message.Role == "tool" && message.ToolSuccess == false));
    }

    [Fact]
    public async Task GetConversationAsync_RestoresPersistedHistoryWithoutCreatingAGreeting()
    {
        var userId = "user123";
        var sessionId = "sess_restored";
        var conversationId = "conversation_restored";
        _stateStore[$"{userId}:{sessionId}"] = new SessionState
        {
            UserId = userId,
            SessionId = sessionId,
            ConversationId = conversationId,
            CurrentCampaignId = "campaign_123",
            WorkflowState = "WAITING_FOR_JOB_SELECTION",
            History = new List<LLMMessage>
            {
                new("user", "https://jobs.example.invalid/role", Timestamp: DateTime.UtcNow.AddMinutes(-1)),
                new("tool_call", "", "fetch_job_url", "{}", Timestamp: DateTime.UtcNow.AddSeconds(-50)),
                new("tool", "", "fetch_job_url", ToolResultJson: "{\"success\":false}", ToolSuccess: false, Timestamp: DateTime.UtcNow.AddSeconds(-45)),
                new("assistant", "I couldn't retrieve the full job description.", Timestamp: DateTime.UtcNow.AddSeconds(-40))
            }
        };

        var restored = await _chatService.GetConversationAsync(userId, sessionId, conversationId);

        restored.ConversationId.Should().Be(conversationId);
        restored.CampaignId.Should().Be("campaign_123");
        restored.Messages.Should().HaveCount(2);
        restored.Messages.Should().NotContain(message => message.Content.Contains("Hi! I'm JobPilot"));
    }

    private sealed class ToolResponseHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var requestBody = request.Content?.ReadAsStringAsync(cancellationToken).GetAwaiter().GetResult() ?? string.Empty;
            var body = requestBody.Contains("fetch_job_url", StringComparison.Ordinal)
                ? "{\"success\":false,\"result\":\"{\\\"foundJobs\\\":0}\",\"error\":\"Unable to retrieve the job description.\"}"
                : "{\"success\":true,\"result\":\"{}\"}";

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            });
        }
    }
}
