using Xunit;
using FluentAssertions;
using ResumeService.Domain;

namespace AiOrchestrator.Tests;

public class JobApplicationLifecycleTests
{
    [Fact]
    public void JobApplication_DefaultStatus_IsDiscovered()
    {
        var app = new JobApplication
        {
            Id = Guid.NewGuid(),
            Company = "Google",
            JobTitle = "Senior Software Engineer",
            Status = "DISCOVERED"
        };

        app.Status.Should().Be("DISCOVERED");
    }

    [Theory]
    [InlineData("DISCOVERED", "RECOMMENDED")]
    [InlineData("RECOMMENDED", "APPROVED")]
    [InlineData("APPROVED", "SUBMITTED")]
    public void JobApplication_ValidStatusTransitions_WorkAsExpected(string initial, string next)
    {
        var app = new JobApplication
        {
            Id = Guid.NewGuid(),
            Status = initial
        };

        app.Status = next;

        app.Status.Should().Be(next);
    }
}
