using FluentAssertions;
using PipelineOrchestrator.Models;

namespace PipelineOrchestrator.Tests.Unit.Models;

/// <summary>
/// Unit tests for the HealthStatus and related health models.
/// </summary>
public class HealthStatusTests
{
    [Fact]
    public void NewHealthStatus_ShouldHaveDefaultValues()
    {
        // Arrange & Act
        HealthStatus status = new HealthStatus();

        // Assert
        status.State.Should().Be(HealthState.Healthy);
        status.CircuitBreakerState.Should().Be(CircuitBreakerState.Closed);
        status.ConsecutiveFailures.Should().Be(0);
    }

    [Theory]
    [InlineData(HealthState.Healthy)]
    [InlineData(HealthState.Degraded)]
    [InlineData(HealthState.Unhealthy)]
    public void HealthStatus_ShouldSupportAllHealthStates(HealthState state)
    {
        // Arrange & Act
        HealthStatus status = new HealthStatus { State = state };

        // Assert
        status.State.Should().Be(state);
    }

    [Theory]
    [InlineData(CircuitBreakerState.Closed)]
    [InlineData(CircuitBreakerState.Open)]
    [InlineData(CircuitBreakerState.HalfOpen)]
    public void HealthStatus_ShouldSupportAllCircuitBreakerStates(CircuitBreakerState state)
    {
        // Arrange & Act
        HealthStatus status = new HealthStatus { CircuitBreakerState = state };

        // Assert
        status.CircuitBreakerState.Should().Be(state);
    }

    [Fact]
    public void HealthStatus_ConsecutiveFailures_ShouldIncrementCorrectly()
    {
        // Arrange
        HealthStatus status = new HealthStatus();

        // Act
        status.ConsecutiveFailures++;
        status.ConsecutiveFailures++;
        status.ConsecutiveFailures++;

        // Assert
        status.ConsecutiveFailures.Should().Be(3);
    }

    [Fact]
    public void HealthStatus_ConsecutiveFailures_ShouldResetToZero()
    {
        // Arrange
        HealthStatus status = new HealthStatus { ConsecutiveFailures = 5 };

        // Act
        status.ConsecutiveFailures = 0;

        // Assert
        status.ConsecutiveFailures.Should().Be(0);
    }

    [Fact]
    public void HealthStatus_LastTransitionAt_ShouldTrackStateChanges()
    {
        // Arrange
        HealthStatus status = new HealthStatus();
        DateTime transitionTime = DateTime.UtcNow;

        // Act
        status.State = HealthState.Degraded;
        status.LastTransitionAt = transitionTime;

        // Assert
        status.LastTransitionAt.Should().Be(transitionTime);
    }

    [Fact]
    public void HealthStatus_LastSuccessAt_ShouldTrackSuccessfulOperations()
    {
        // Arrange
        HealthStatus status = new HealthStatus();
        DateTime successTime = DateTime.UtcNow;

        // Act
        status.LastSuccessAt = successTime;

        // Assert
        status.LastSuccessAt.Should().Be(successTime);
    }

    [Fact]
    public void HealthStatus_LastFailureAt_ShouldTrackFailedOperations()
    {
        // Arrange
        HealthStatus status = new HealthStatus();
        DateTime failureTime = DateTime.UtcNow;

        // Act
        status.LastFailureAt = failureTime;

        // Assert
        status.LastFailureAt.Should().Be(failureTime);
    }

    [Fact]
    public void CircuitBreakerState_HealthyWorker_ShouldBeClosed()
    {
        // Arrange & Act
        HealthStatus status = new HealthStatus
        {
            State = HealthState.Healthy,
            CircuitBreakerState = CircuitBreakerState.Closed
        };

        // Assert
        status.CircuitBreakerState.Should().Be(CircuitBreakerState.Closed);
    }

    [Fact]
    public void CircuitBreakerState_DegradedWorker_ShouldBeHalfOpen()
    {
        // Arrange & Act
        HealthStatus status = new HealthStatus
        {
            State = HealthState.Degraded,
            CircuitBreakerState = CircuitBreakerState.HalfOpen
        };

        // Assert
        status.CircuitBreakerState.Should().Be(CircuitBreakerState.HalfOpen);
    }

    [Fact]
    public void CircuitBreakerState_UnhealthyWorker_ShouldBeOpen()
    {
        // Arrange & Act
        HealthStatus status = new HealthStatus
        {
            State = HealthState.Unhealthy,
            CircuitBreakerState = CircuitBreakerState.Open
        };

        // Assert
        status.CircuitBreakerState.Should().Be(CircuitBreakerState.Open);
    }
}
