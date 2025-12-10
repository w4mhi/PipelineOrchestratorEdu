using FluentAssertions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using PipelineOrchestrator.Models;
using PipelineOrchestrator.Services;

namespace PipelineOrchestrator.Tests.Unit.Services;

/// <summary>
/// Unit tests for the HealthMonitorService.
/// </summary>
public class HealthMonitorServiceTests
{
    private readonly Mock<ILogger<HealthMonitorService>> loggerMock;
    private readonly Mock<IPipelineOrchestrator> orchestratorMock;
    private readonly PipelineConfig config;
    private readonly IOptions<PipelineConfig> configOptions;

    public HealthMonitorServiceTests()
    {
        this.loggerMock = new Mock<ILogger<HealthMonitorService>>();
        this.orchestratorMock = new Mock<IPipelineOrchestrator>();
        this.config = CreateTestConfig();
        this.configOptions = Options.Create(this.config);
    }

    private static PipelineConfig CreateTestConfig()
    {
        return new PipelineConfig
        {
            Stages = new List<StageConfig>
            {
                new StageConfig
                {
                    StageNumber = 1,
                    StageName = "Generator",
                    ActionName = WorkerActionNames.Generator,
                    FastWorkerCount = 1
                },
                new StageConfig
                {
                    StageNumber = 2,
                    StageName = "Processor",
                    ActionName = WorkerActionNames.Prime,
                    FastWorkerCount = 1
                }
            },
            Health = new HealthConfig
            {
                HealthCheckIntervalMs = 100,
                HealthCheckTimeoutSeconds = 15,
                MaxMissedHeartbeats = 3
            }
        };
    }

    private HealthMonitorService CreateService()
    {
        return new HealthMonitorService(
            this.configOptions,
            this.orchestratorMock.Object,
            this.loggerMock.Object);
    }

    [Fact]
    public async Task GetWorkerHealthAsync_ShouldReturnWorkerHealth()
    {
        // Arrange
        HealthMonitorService service = this.CreateService();
        WorkerInfo worker = new WorkerInfo
        {
            WorkerId = "W1",
            HealthStatus = new HealthStatus { State = HealthState.Healthy }
        };
        this.orchestratorMock.Setup(o => o.GetWorkerAsync("W1")).ReturnsAsync(worker);

        // Act
        HealthStatus? health = await service.GetWorkerHealthAsync("W1");

        // Assert
        health.Should().NotBeNull();
        health!.State.Should().Be(HealthState.Healthy);
    }

    [Fact]
    public async Task GetWorkerHealthAsync_WhenWorkerNotFound_ShouldReturnNull()
    {
        // Arrange
        HealthMonitorService service = this.CreateService();
        this.orchestratorMock.Setup(o => o.GetWorkerAsync("Unknown")).ReturnsAsync((WorkerInfo?)null);

        // Act
        HealthStatus? health = await service.GetWorkerHealthAsync("Unknown");

        // Assert
        health.Should().BeNull();
    }

    [Fact]
    public async Task UpdateHealthStatusAsync_ShouldUpdateWorkerState()
    {
        // Arrange
        HealthMonitorService service = this.CreateService();
        WorkerInfo worker = new WorkerInfo
        {
            WorkerId = "W1",
            HealthStatus = new HealthStatus { State = HealthState.Healthy }
        };
        this.orchestratorMock.Setup(o => o.GetWorkerAsync("W1")).ReturnsAsync(worker);

        // Act
        await service.UpdateHealthStatusAsync("W1", HealthState.Degraded);

        // Assert
        worker.HealthStatus.State.Should().Be(HealthState.Degraded);
        worker.HealthStatus.CircuitBreakerState.Should().Be(CircuitBreakerState.HalfOpen);
    }

    [Fact]
    public async Task UpdateHealthStatusAsync_HealthyState_ShouldSetClosedCircuitBreaker()
    {
        // Arrange
        HealthMonitorService service = this.CreateService();
        WorkerInfo worker = new WorkerInfo
        {
            WorkerId = "W1",
            HealthStatus = new HealthStatus { State = HealthState.Degraded, CircuitBreakerState = CircuitBreakerState.HalfOpen }
        };
        this.orchestratorMock.Setup(o => o.GetWorkerAsync("W1")).ReturnsAsync(worker);

        // Act
        await service.UpdateHealthStatusAsync("W1", HealthState.Healthy);

        // Assert
        worker.HealthStatus.State.Should().Be(HealthState.Healthy);
        worker.HealthStatus.CircuitBreakerState.Should().Be(CircuitBreakerState.Closed);
    }

    [Fact]
    public async Task UpdateHealthStatusAsync_UnhealthyState_ShouldSetOpenCircuitBreaker()
    {
        // Arrange
        HealthMonitorService service = this.CreateService();
        WorkerInfo worker = new WorkerInfo
        {
            WorkerId = "W1",
            HealthStatus = new HealthStatus { State = HealthState.Healthy }
        };
        this.orchestratorMock.Setup(o => o.GetWorkerAsync("W1")).ReturnsAsync(worker);

        // Act
        await service.UpdateHealthStatusAsync("W1", HealthState.Unhealthy);

        // Assert
        worker.HealthStatus.State.Should().Be(HealthState.Unhealthy);
        worker.HealthStatus.CircuitBreakerState.Should().Be(CircuitBreakerState.Open);
    }

    [Fact]
    public async Task UpdateHealthStatusAsync_WithCircuitBreakerState_ShouldUpdateBoth()
    {
        // Arrange
        HealthMonitorService service = this.CreateService();
        WorkerInfo worker = new WorkerInfo
        {
            WorkerId = "W1",
            HealthStatus = new HealthStatus()
        };
        this.orchestratorMock.Setup(o => o.GetWorkerAsync("W1")).ReturnsAsync(worker);

        // Act
        await service.UpdateHealthStatusAsync("W1", HealthState.Degraded, CircuitBreakerState.HalfOpen);

        // Assert
        worker.HealthStatus.State.Should().Be(HealthState.Degraded);
        worker.HealthStatus.CircuitBreakerState.Should().Be(CircuitBreakerState.HalfOpen);
    }

    [Fact]
    public async Task TrackWorkerHealthAsync_OnSuccess_ShouldResetFailures()
    {
        // Arrange
        HealthMonitorService service = this.CreateService();
        WorkerInfo worker = new WorkerInfo
        {
            WorkerId = "W1",
            HealthStatus = new HealthStatus { ConsecutiveFailures = 2 }
        };
        this.orchestratorMock.Setup(o => o.GetWorkerAsync("W1")).ReturnsAsync(worker);

        // Act
        await service.TrackWorkerHealthAsync("W1", success: true, responseTimeMs: 100);

        // Assert
        worker.HealthStatus.ConsecutiveFailures.Should().Be(0);
        worker.LastHeartbeatAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task TrackWorkerHealthAsync_OnFailure_ShouldIncrementFailures()
    {
        // Arrange
        HealthMonitorService service = this.CreateService();
        WorkerInfo worker = new WorkerInfo
        {
            WorkerId = "W1",
            HealthStatus = new HealthStatus { ConsecutiveFailures = 1 }
        };
        this.orchestratorMock.Setup(o => o.GetWorkerAsync("W1")).ReturnsAsync(worker);

        // Act
        await service.TrackWorkerHealthAsync("W1", success: false, responseTimeMs: 100);

        // Assert
        worker.HealthStatus.ConsecutiveFailures.Should().Be(2);
    }

    [Fact]
    public async Task ShouldAttemptRecoveryAsync_WhenHalfOpen_ShouldReturnTrue()
    {
        // Arrange
        HealthMonitorService service = this.CreateService();
        WorkerInfo worker = new WorkerInfo
        {
            WorkerId = "W1",
            HealthStatus = new HealthStatus { CircuitBreakerState = CircuitBreakerState.HalfOpen }
        };
        this.orchestratorMock.Setup(o => o.GetWorkerAsync("W1")).ReturnsAsync(worker);

        // Act
        bool shouldRecover = await service.ShouldAttemptRecoveryAsync("W1");

        // Assert
        shouldRecover.Should().BeTrue();
    }

    [Fact]
    public async Task ShouldAttemptRecoveryAsync_WhenClosed_ShouldReturnFalse()
    {
        // Arrange
        HealthMonitorService service = this.CreateService();
        WorkerInfo worker = new WorkerInfo
        {
            WorkerId = "W1",
            HealthStatus = new HealthStatus { CircuitBreakerState = CircuitBreakerState.Closed }
        };
        this.orchestratorMock.Setup(o => o.GetWorkerAsync("W1")).ReturnsAsync(worker);

        // Act
        bool shouldRecover = await service.ShouldAttemptRecoveryAsync("W1");

        // Assert
        shouldRecover.Should().BeFalse();
    }

    [Fact]
    public async Task InitiateRecoveryAsync_ShouldSetDegradedStateAndHalfOpen()
    {
        // Arrange
        HealthMonitorService service = this.CreateService();
        WorkerInfo worker = new WorkerInfo
        {
            WorkerId = "W1",
            HealthStatus = new HealthStatus
            {
                State = HealthState.Unhealthy,
                CircuitBreakerState = CircuitBreakerState.Open,
                ConsecutiveFailures = 5
            }
        };
        this.orchestratorMock.Setup(o => o.GetWorkerAsync("W1")).ReturnsAsync(worker);

        // Act
        await service.InitiateRecoveryAsync("W1");

        // Assert
        worker.HealthStatus.State.Should().Be(HealthState.Degraded);
        worker.HealthStatus.CircuitBreakerState.Should().Be(CircuitBreakerState.HalfOpen);
        worker.HealthStatus.ConsecutiveFailures.Should().Be(0);
    }

    [Fact]
    public async Task TrackWorkerHealthAsync_ShouldUpdateAverageProcessingTime()
    {
        // Arrange
        HealthMonitorService service = this.CreateService();
        WorkerInfo worker = new WorkerInfo
        {
            WorkerId = "W1",
            AverageProcessingTimeMs = 100.0
        };
        this.orchestratorMock.Setup(o => o.GetWorkerAsync("W1")).ReturnsAsync(worker);

        // Act
        await service.TrackWorkerHealthAsync("W1", success: true, responseTimeMs: 200);

        // Assert
        // New average = (100 * 0.9) + (200 * 0.1) = 90 + 20 = 110
        worker.AverageProcessingTimeMs.Should().BeApproximately(110.0, 0.01);
    }
}
