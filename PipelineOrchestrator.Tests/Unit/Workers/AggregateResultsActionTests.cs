using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using Polly;
using PipelineOrchestrator.Models;
using PipelineOrchestrator.Services;
using PipelineOrchestrator.Workers;
using TaskStatus = PipelineOrchestrator.Models.TaskStatus;

namespace PipelineOrchestrator.Tests.Unit.Workers;

/// <summary>
/// Unit tests for the AggregateResultsAction worker action.
/// </summary>
public class AggregateResultsActionTests
{
    private readonly Mock<IPipelineOrchestrator> orchestratorMock;
    private readonly Mock<IHealthMonitor> healthMonitorMock;
    private readonly Mock<IMetricsCollector> metricsCollectorMock;
    private readonly Mock<ILogger> loggerMock;
    private readonly PipelineConfig config;

    public AggregateResultsActionTests()
    {
        this.orchestratorMock = new Mock<IPipelineOrchestrator>();
        this.healthMonitorMock = new Mock<IHealthMonitor>();
        this.metricsCollectorMock = new Mock<IMetricsCollector>();
        this.loggerMock = new Mock<ILogger>();
        this.config = CreateTestConfig();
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
                    FastWorkerCount = 1,
                    OutputQueueCapacity = 10
                },
                new StageConfig
                {
                    StageNumber = 2,
                    StageName = "Processor",
                    ActionName = WorkerActionNames.Prime,
                    FastWorkerCount = 1,
                    OutputQueueCapacity = 20
                },
                new StageConfig
                {
                    StageNumber = 3,
                    StageName = "Aggregator",
                    ActionName = WorkerActionNames.Fibonacci,
                    FastWorkerCount = 1,
                    OutputQueueCapacity = 30
                }
            },
            Queue = new QueueConfig { QueueWriteTimeoutMs = 1000 },
            Tasks = new TaskConfig(),
            Health = new HealthConfig(),
            General = new GeneralConfig()
        };
    }

    private WorkerContext CreateContext()
    {
        return new WorkerContext
        {
            WorkerId = "Aggregator-1",
            StageId = StageId.Stage3,
            Capability = WorkerCapability.Fast,
            WorkerInfo = new WorkerInfo
            {
                WorkerId = "Aggregator-1",
                StageId = StageId.Stage3,
                HealthStatus = new HealthStatus { State = HealthState.Healthy }
            },
            Orchestrator = this.orchestratorMock.Object,
            HealthMonitor = this.healthMonitorMock.Object,
            MetricsCollector = this.metricsCollectorMock.Object,
            Config = this.config,
            Logger = this.loggerMock.Object,
            Random = new Random(42),
            RetryPipeline = ResiliencePipeline.Empty,
            MinDelayMs = 0,
            MaxDelayMs = 0
        };
    }

    private static PipelineTask CreateTestTask()
    {
        return new PipelineTask
        {
            ComputationalRange = new ComputationalRange { Start = 0, End = 10 },
            Priority = TaskPriority.Medium,
            Status = TaskStatus.Completed,
            Result = new TaskResult
            {
                PrimeCount = 5,
                Primes = new List<int> { 2, 3, 5, 7, 11 }
            }
        };
    }

    [Fact]
    public async Task ExecuteAsync_WhenNoTaskAvailable_ShouldReturnWithoutProcessing()
    {
        // Arrange
        AggregateResultsAction action = new AggregateResultsAction();
        WorkerContext context = this.CreateContext();
        
        this.orchestratorMock.Setup(o => o.DequeueTaskAsync(StageId.Stage3))
            .ReturnsAsync((PipelineTask?)null);

        // Act
        await action.ExecuteAsync(context, CancellationToken.None);

        // Assert
        this.metricsCollectorMock.Verify(m => m.RecordThroughput(It.IsAny<StageId>(), It.IsAny<int>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_WhenTaskAvailable_ShouldCalculateFibonacci()
    {
        // Arrange
        AggregateResultsAction action = new AggregateResultsAction();
        WorkerContext context = this.CreateContext();
        PipelineTask task = CreateTestTask();
        
        this.orchestratorMock.Setup(o => o.DequeueTaskAsync(StageId.Stage3)).ReturnsAsync(task);
        this.orchestratorMock.Setup(o => o.WriteToOutputQueueAsync(
            It.IsAny<PipelineTask>(), 
            It.IsAny<StageId>(), 
            It.IsAny<int>(),
            It.IsAny<CancellationToken>())).ReturnsAsync(true);

        // Act
        await action.ExecuteAsync(context, CancellationToken.None);

        // Assert - Fibonacci was calculated (we verify by throughput recording)
        this.metricsCollectorMock.Verify(m => m.RecordThroughput(StageId.Stage3, 1), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_ShouldUpdateWorkerHeartbeat()
    {
        // Arrange
        AggregateResultsAction action = new AggregateResultsAction();
        WorkerContext context = this.CreateContext();
        DateTime beforeExecution = context.WorkerInfo.LastHeartbeatAt;
        
        this.orchestratorMock.Setup(o => o.DequeueTaskAsync(StageId.Stage3))
            .ReturnsAsync((PipelineTask?)null);

        // Act
        await Task.Delay(10);
        await action.ExecuteAsync(context, CancellationToken.None);

        // Assert
        context.WorkerInfo.LastHeartbeatAt.Should().BeOnOrAfter(beforeExecution);
    }

    [Fact]
    public async Task ExecuteAsync_ShouldIncrementTasksCompleted()
    {
        // Arrange
        AggregateResultsAction action = new AggregateResultsAction();
        WorkerContext context = this.CreateContext();
        PipelineTask task = CreateTestTask();
        int initialCount = context.WorkerInfo.TasksCompletedCount;
        
        this.orchestratorMock.Setup(o => o.DequeueTaskAsync(StageId.Stage3)).ReturnsAsync(task);
        this.orchestratorMock.Setup(o => o.WriteToOutputQueueAsync(
            It.IsAny<PipelineTask>(), 
            It.IsAny<StageId>(), 
            It.IsAny<int>(),
            It.IsAny<CancellationToken>())).ReturnsAsync(true);

        // Act
        await action.ExecuteAsync(context, CancellationToken.None);

        // Assert
        context.WorkerInfo.TasksCompletedCount.Should().Be(initialCount + 1);
    }

    [Fact]
    public async Task ExecuteAsync_ShouldRecordThroughput()
    {
        // Arrange
        AggregateResultsAction action = new AggregateResultsAction();
        WorkerContext context = this.CreateContext();
        PipelineTask task = CreateTestTask();
        
        this.orchestratorMock.Setup(o => o.DequeueTaskAsync(StageId.Stage3)).ReturnsAsync(task);
        this.orchestratorMock.Setup(o => o.WriteToOutputQueueAsync(
            It.IsAny<PipelineTask>(), 
            It.IsAny<StageId>(), 
            It.IsAny<int>(),
            It.IsAny<CancellationToken>())).ReturnsAsync(true);

        // Act
        await action.ExecuteAsync(context, CancellationToken.None);

        // Assert
        this.metricsCollectorMock.Verify(m => m.RecordThroughput(StageId.Stage3, 1), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_ShouldWriteToOutputQueue()
    {
        // Arrange
        AggregateResultsAction action = new AggregateResultsAction();
        WorkerContext context = this.CreateContext();
        PipelineTask task = CreateTestTask();
        
        this.orchestratorMock.Setup(o => o.DequeueTaskAsync(StageId.Stage3)).ReturnsAsync(task);
        this.orchestratorMock.Setup(o => o.WriteToOutputQueueAsync(
            It.IsAny<PipelineTask>(), 
            It.IsAny<StageId>(), 
            It.IsAny<int>(),
            It.IsAny<CancellationToken>())).ReturnsAsync(true);

        // Act
        await action.ExecuteAsync(context, CancellationToken.None);

        // Assert
        this.orchestratorMock.Verify(o => o.WriteToOutputQueueAsync(
            task, 
            StageId.Stage3, 
            It.IsAny<int>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_WhenQueueWriteFails_ShouldMarkWorkerDegraded()
    {
        // Arrange
        AggregateResultsAction action = new AggregateResultsAction();
        WorkerContext context = this.CreateContext();
        PipelineTask task = CreateTestTask();
        
        this.orchestratorMock.Setup(o => o.DequeueTaskAsync(StageId.Stage3)).ReturnsAsync(task);
        this.orchestratorMock.Setup(o => o.WriteToOutputQueueAsync(
            It.IsAny<PipelineTask>(), 
            It.IsAny<StageId>(), 
            It.IsAny<int>(),
            It.IsAny<CancellationToken>())).ReturnsAsync(false);

        // Act
        await action.ExecuteAsync(context, CancellationToken.None);

        // Assert
        this.healthMonitorMock.Verify(h => h.UpdateHealthStatusAsync(
            context.WorkerId,
            HealthState.Degraded,
            CircuitBreakerState.HalfOpen), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_WhenCancelled_ShouldThrowOperationCanceledException()
    {
        // Arrange
        AggregateResultsAction action = new AggregateResultsAction();
        WorkerContext context = new WorkerContext
        {
            WorkerId = "Aggregator-1",
            StageId = StageId.Stage3,
            Capability = WorkerCapability.Slow,
            WorkerInfo = new WorkerInfo
            {
                WorkerId = "Aggregator-1",
                StageId = StageId.Stage3,
                HealthStatus = new HealthStatus { State = HealthState.Healthy }
            },
            Orchestrator = this.orchestratorMock.Object,
            HealthMonitor = this.healthMonitorMock.Object,
            MetricsCollector = this.metricsCollectorMock.Object,
            Config = this.config,
            Logger = this.loggerMock.Object,
            Random = new Random(42),
            RetryPipeline = ResiliencePipeline.Empty,
            MinDelayMs = 100,
            MaxDelayMs = 200 // Slow delays for cancellation test
        };
        
        PipelineTask task = new PipelineTask
        {
            ComputationalRange = new ComputationalRange { Start = 0, End = 30 },
            Priority = TaskPriority.Medium,
            Status = TaskStatus.Completed
        };
        
        this.orchestratorMock.Setup(o => o.DequeueTaskAsync(StageId.Stage3)).ReturnsAsync(task);

        using CancellationTokenSource cts = new CancellationTokenSource();
        cts.Cancel();

        // Act & Assert
        await Assert.ThrowsAsync<OperationCanceledException>(
            () => action.ExecuteAsync(context, cts.Token));
    }

    [Fact]
    public async Task ExecuteAsync_WithSlowWorker_ShouldStillComplete()
    {
        // Arrange
        AggregateResultsAction action = new AggregateResultsAction();
        WorkerContext context = new WorkerContext
        {
            WorkerId = "Aggregator-1",
            StageId = StageId.Stage3,
            Capability = WorkerCapability.Slow,
            WorkerInfo = new WorkerInfo
            {
                WorkerId = "Aggregator-1",
                StageId = StageId.Stage3,
                HealthStatus = new HealthStatus { State = HealthState.Healthy }
            },
            Orchestrator = this.orchestratorMock.Object,
            HealthMonitor = this.healthMonitorMock.Object,
            MetricsCollector = this.metricsCollectorMock.Object,
            Config = this.config,
            Logger = this.loggerMock.Object,
            Random = new Random(42),
            RetryPipeline = ResiliencePipeline.Empty,
            MinDelayMs = 1,
            MaxDelayMs = 2
        };
        
        PipelineTask task = new PipelineTask
        {
            ComputationalRange = new ComputationalRange { Start = 0, End = 5 }, // Small range
            Priority = TaskPriority.Medium,
            Status = TaskStatus.Completed
        };
        
        this.orchestratorMock.Setup(o => o.DequeueTaskAsync(StageId.Stage3)).ReturnsAsync(task);
        this.orchestratorMock.Setup(o => o.WriteToOutputQueueAsync(
            It.IsAny<PipelineTask>(), 
            It.IsAny<StageId>(), 
            It.IsAny<int>(),
            It.IsAny<CancellationToken>())).ReturnsAsync(true);

        // Act
        await action.ExecuteAsync(context, CancellationToken.None);

        // Assert
        this.metricsCollectorMock.Verify(m => m.RecordThroughput(StageId.Stage3, 1), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_WithZeroDelay_ShouldProcessFast()
    {
        // Arrange
        AggregateResultsAction action = new AggregateResultsAction();
        WorkerContext context = this.CreateContext();
        PipelineTask task = new PipelineTask
        {
            ComputationalRange = new ComputationalRange { Start = 0, End = 30 }, // Max range
            Priority = TaskPriority.Medium,
            Status = TaskStatus.Completed
        };
        
        this.orchestratorMock.Setup(o => o.DequeueTaskAsync(StageId.Stage3)).ReturnsAsync(task);
        this.orchestratorMock.Setup(o => o.WriteToOutputQueueAsync(
            It.IsAny<PipelineTask>(), 
            It.IsAny<StageId>(), 
            It.IsAny<int>(),
            It.IsAny<CancellationToken>())).ReturnsAsync(true);

        // Act
        DateTime start = DateTime.UtcNow;
        await action.ExecuteAsync(context, CancellationToken.None);
        TimeSpan duration = DateTime.UtcNow - start;

        // Assert - Should complete very fast with no delays
        duration.TotalSeconds.Should().BeLessThan(1);
    }

    [Fact]
    public async Task ExecuteAsync_ShouldRespectFibonacciLimit()
    {
        // Arrange
        AggregateResultsAction action = new AggregateResultsAction();
        WorkerContext context = this.CreateContext();
        PipelineTask task = new PipelineTask
        {
            ComputationalRange = new ComputationalRange { Start = 0, End = 100 }, // Beyond limit
            Priority = TaskPriority.Medium,
            Status = TaskStatus.Completed
        };
        
        this.orchestratorMock.Setup(o => o.DequeueTaskAsync(StageId.Stage3)).ReturnsAsync(task);
        this.orchestratorMock.Setup(o => o.WriteToOutputQueueAsync(
            It.IsAny<PipelineTask>(), 
            It.IsAny<StageId>(), 
            It.IsAny<int>(),
            It.IsAny<CancellationToken>())).ReturnsAsync(true);

        // Act - Should not throw or take forever
        await action.ExecuteAsync(context, CancellationToken.None);

        // Assert
        this.metricsCollectorMock.Verify(m => m.RecordThroughput(StageId.Stage3, 1), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_WithNullHealthMonitor_ShouldNotThrow()
    {
        // Arrange
        AggregateResultsAction action = new AggregateResultsAction();
        WorkerContext context = new WorkerContext
        {
            WorkerId = "Aggregator-1",
            StageId = StageId.Stage3,
            Capability = WorkerCapability.Fast,
            WorkerInfo = new WorkerInfo
            {
                WorkerId = "Aggregator-1",
                StageId = StageId.Stage3,
                HealthStatus = new HealthStatus { State = HealthState.Healthy }
            },
            Orchestrator = this.orchestratorMock.Object,
            HealthMonitor = null!, // Null health monitor
            MetricsCollector = this.metricsCollectorMock.Object,
            Config = this.config,
            Logger = this.loggerMock.Object,
            Random = new Random(42),
            RetryPipeline = ResiliencePipeline.Empty,
            MinDelayMs = 0,
            MaxDelayMs = 0
        };
        
        PipelineTask task = CreateTestTask();
        this.orchestratorMock.Setup(o => o.DequeueTaskAsync(StageId.Stage3)).ReturnsAsync(task);
        this.orchestratorMock.Setup(o => o.WriteToOutputQueueAsync(
            It.IsAny<PipelineTask>(), 
            It.IsAny<StageId>(), 
            It.IsAny<int>(),
            It.IsAny<CancellationToken>())).ReturnsAsync(false); // Queue write fails

        // Act & Assert - Should not throw even with null health monitor
        Func<Task> act = () => action.ExecuteAsync(context, CancellationToken.None);
        await act.Should().NotThrowAsync();
    }
}
