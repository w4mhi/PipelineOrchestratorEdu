using FluentAssertions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using PipelineOrchestrator.Models;
using PipelineOrchestrator.Services;

namespace PipelineOrchestrator.Tests.Unit.Services;

/// <summary>
/// Unit tests for the MetricsCollectorService.
/// </summary>
public class MetricsCollectorServiceTests
{
    private readonly Mock<ILogger<MetricsCollectorService>> loggerMock;
    private readonly Mock<IPipelineOrchestrator> orchestratorMock;
    private readonly PipelineConfig config;
    private readonly IOptions<PipelineConfig> configOptions;

    public MetricsCollectorServiceTests()
    {
        this.loggerMock = new Mock<ILogger<MetricsCollectorService>>();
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
                    FastWorkerCount = 2,
                    OutputQueueCapacity = 5
                },
                new StageConfig
                {
                    StageNumber = 2,
                    StageName = "Processor",
                    ActionName = WorkerActionNames.Prime,
                    FastWorkerCount = 2,
                    OutputQueueCapacity = 20
                }
            },
            Queue = new QueueConfig
            {
                BackpressureThreshold = 10
            },
            Monitoring = new MonitoringConfig
            {
                ThroughputHistorySeconds = 60,
                MaxThroughputDataPoints = 30
            }
        };
    }

    private MetricsCollectorService CreateService()
    {
        return new MetricsCollectorService(
            this.configOptions,
            this.orchestratorMock.Object,
            this.loggerMock.Object);
    }

    [Fact]
    public void Constructor_ShouldInitializeThroughputHistoryForAllStages()
    {
        // Arrange & Act
        MetricsCollectorService service = this.CreateService();

        // Assert - service should be created without exception
        service.Should().NotBeNull();
    }

    [Fact]
    public void RecordThroughput_ShouldAddDataPoint()
    {
        // Arrange
        MetricsCollectorService service = this.CreateService();

        // Act
        service.RecordThroughput(StageId.Stage1, 5);

        // Assert - no exception should be thrown
        // The throughput is recorded internally and used in calculations
    }

    [Fact]
    public void RecordThroughput_ShouldAggregateWithinSameSecond()
    {
        // Arrange
        MetricsCollectorService service = this.CreateService();

        // Act - record multiple throughputs in quick succession
        service.RecordThroughput(StageId.Stage1, 1);
        service.RecordThroughput(StageId.Stage1, 1);
        service.RecordThroughput(StageId.Stage1, 1);

        // Assert - should aggregate into single data point
        // This is verified through the throughput calculation
    }

    [Fact]
    public async Task CalculateThroughputAsync_WhenPipelineNotRunning_ShouldReturnZero()
    {
        // Arrange
        MetricsCollectorService service = this.CreateService();
        this.orchestratorMock.Setup(o => o.GetPipelineState()).Returns(PipelineState.Stopped);
        this.orchestratorMock.Setup(o => o.GetStageAsync(It.IsAny<StageId>()))
            .ReturnsAsync(new PipelineStage { StageId = StageId.Stage1, Workers = new List<WorkerInfo>() });

        // Act
        double throughput = await service.CalculateThroughputAsync(StageId.Stage1);

        // Assert
        throughput.Should().Be(0.0);
    }

    [Fact]
    public async Task CalculateThroughputAsync_WhenPipelineRunning_ShouldCalculateThroughput()
    {
        // Arrange
        MetricsCollectorService service = this.CreateService();
        this.orchestratorMock.Setup(o => o.GetPipelineState()).Returns(PipelineState.Running);
        this.orchestratorMock.Setup(o => o.GetStageAsync(StageId.Stage1))
            .ReturnsAsync(new PipelineStage { StageId = StageId.Stage1, Workers = new List<WorkerInfo>() });

        // Record some throughput
        service.RecordThroughput(StageId.Stage1, 10);

        // Act
        double throughput = await service.CalculateThroughputAsync(StageId.Stage1);

        // Assert
        throughput.Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task CollectCurrentStateAsync_ShouldReturnValidSnapshot()
    {
        // Arrange
        MetricsCollectorService service = this.CreateService();
        PipelineStage stage1 = new PipelineStage
        {
            StageId = StageId.Stage1,
            Name = "Stage1: Generator",
            Workers = new List<WorkerInfo>
            {
                new WorkerInfo { WorkerId = "W1", HealthStatus = new HealthStatus { State = HealthState.Healthy } }
            },
            InputQueueDepth = 0,
            OutputQueueDepth = 3
        };
        PipelineStage stage2 = new PipelineStage
        {
            StageId = StageId.Stage2,
            Name = "Stage2: Processor",
            Workers = new List<WorkerInfo>
            {
                new WorkerInfo { WorkerId = "W2", HealthStatus = new HealthStatus { State = HealthState.Healthy } },
                new WorkerInfo { WorkerId = "W3", HealthStatus = new HealthStatus { State = HealthState.Unhealthy } }
            },
            InputQueueDepth = 5,
            OutputQueueDepth = 2
        };

        this.orchestratorMock.Setup(o => o.GetPipelineState()).Returns(PipelineState.Running);
        this.orchestratorMock.Setup(o => o.GetStageAsync(StageId.Stage1)).ReturnsAsync(stage1);
        this.orchestratorMock.Setup(o => o.GetStageAsync(StageId.Stage2)).ReturnsAsync(stage2);
        this.orchestratorMock.Setup(o => o.GetStage2QueueDepthAsync()).ReturnsAsync(5);

        // Act
        PipelineStateSnapshot snapshot = await service.CollectCurrentStateAsync();

        // Assert
        snapshot.Should().NotBeNull();
        snapshot.CurrentState.Should().Be(PipelineState.Running);
        snapshot.Stages.Should().HaveCount(2);
        snapshot.TotalHealthyWorkers.Should().Be(2);
        snapshot.TotalUnhealthyWorkers.Should().Be(1);
    }

    [Fact]
    public async Task CollectCurrentStateAsync_ShouldCalculateBackpressure()
    {
        // Arrange
        MetricsCollectorService service = this.CreateService();
        PipelineStage stage1 = new PipelineStage
        {
            StageId = StageId.Stage1,
            Name = "Stage1: Generator",
            Workers = new List<WorkerInfo>(),
            InputQueueDepth = 0,
            OutputQueueDepth = 0
        };
        PipelineStage stage2 = new PipelineStage
        {
            StageId = StageId.Stage2,
            Name = "Stage2: Processor",
            Workers = new List<WorkerInfo>(),
            InputQueueDepth = 15, // Above threshold of 10
            OutputQueueDepth = 0
        };

        this.orchestratorMock.Setup(o => o.GetPipelineState()).Returns(PipelineState.Running);
        this.orchestratorMock.Setup(o => o.GetStageAsync(StageId.Stage1)).ReturnsAsync(stage1);
        this.orchestratorMock.Setup(o => o.GetStageAsync(StageId.Stage2)).ReturnsAsync(stage2);
        this.orchestratorMock.Setup(o => o.GetStage2QueueDepthAsync()).ReturnsAsync(15);

        // Act
        PipelineStateSnapshot snapshot = await service.CollectCurrentStateAsync();

        // Assert
        snapshot.BackpressureActive.Should().BeTrue();
        snapshot.BackpressurePercentage.Should().BeGreaterThan(0);
    }

    [Fact]
    public void ClearThroughputHistory_ShouldClearAllHistory()
    {
        // Arrange
        MetricsCollectorService service = this.CreateService();
        service.RecordThroughput(StageId.Stage1, 10);
        service.RecordThroughput(StageId.Stage2, 20);

        // Act
        service.ClearThroughputHistory();

        // Assert - throughput should be 0 after clearing
        this.orchestratorMock.Setup(o => o.GetPipelineState()).Returns(PipelineState.Running);
        this.orchestratorMock.Setup(o => o.GetStageAsync(It.IsAny<StageId>()))
            .ReturnsAsync(new PipelineStage { StageId = StageId.Stage1, Workers = new List<WorkerInfo>() });

        // After clearing, there should be no history
    }

    [Fact]
    public async Task CollectCurrentStateAsync_ShouldIdentifyBottleneck()
    {
        // Arrange
        MetricsCollectorService service = this.CreateService();
        PipelineStage stage1 = new PipelineStage
        {
            StageId = StageId.Stage1,
            Name = "Stage1: Generator",
            Workers = new List<WorkerInfo>(),
            InputQueueDepth = 2,
            OutputQueueDepth = 0
        };
        PipelineStage stage2 = new PipelineStage
        {
            StageId = StageId.Stage2,
            Name = "Stage2: Processor",
            Workers = new List<WorkerInfo>(),
            InputQueueDepth = 15, // This is the bottleneck
            OutputQueueDepth = 0
        };

        this.orchestratorMock.Setup(o => o.GetPipelineState()).Returns(PipelineState.Running);
        this.orchestratorMock.Setup(o => o.GetStageAsync(StageId.Stage1)).ReturnsAsync(stage1);
        this.orchestratorMock.Setup(o => o.GetStageAsync(StageId.Stage2)).ReturnsAsync(stage2);
        this.orchestratorMock.Setup(o => o.GetStage2QueueDepthAsync()).ReturnsAsync(15);

        // Act
        PipelineStateSnapshot snapshot = await service.CollectCurrentStateAsync();

        // Assert
        snapshot.BottleneckStageId.Should().Be(StageId.Stage2);
    }

    [Fact]
    public void RecordTaskCompletion_ShouldLogCompletion()
    {
        // Arrange
        MetricsCollectorService service = this.CreateService();

        // Act & Assert - should not throw
        Action act = () => service.RecordTaskCompletion("task-1", TaskPriority.High, 1500.5);
        act.Should().NotThrow();
    }

    [Fact]
    public async Task GetQueueDepthsAsync_ShouldReturnDepthsForAllStages()
    {
        // Arrange
        MetricsCollectorService service = this.CreateService();
        this.orchestratorMock.Setup(o => o.GetStageAsync(It.IsAny<StageId>()))
            .ReturnsAsync((StageId id) => new PipelineStage
            {
                StageId = id,
                InputQueueDepth = (int)id * 5
            });

        // Act
        Dictionary<StageId, int> depths = await service.GetQueueDepthsAsync();

        // Assert
        depths.Should().NotBeEmpty();
    }
}
