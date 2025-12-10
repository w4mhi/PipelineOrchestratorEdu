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
/// Unit tests for the ProcessTaskAction worker action.
/// </summary>
public class ProcessTaskActionTests
{
    private readonly Mock<IPipelineOrchestrator> orchestratorMock;
    private readonly Mock<IHealthMonitor> healthMonitorMock;
    private readonly Mock<IMetricsCollector> metricsCollectorMock;
    private readonly Mock<ILogger> loggerMock;
    private readonly PipelineConfig config;

    public ProcessTaskActionTests()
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
                }
            },
            Queue = new QueueConfig { QueueWriteTimeoutMs = 1000 },
            Tasks = new TaskConfig
            {
                MaxTaskRetries = 3,
                MaxPrimesCalculated = 100,
                MaxPrimesStored = 10
            },
            Health = new HealthConfig
            {
                WorkerFailureProbability = 0.0 // No random failures for testing
            },
            General = new GeneralConfig()
        };
    }

    private WorkerContext CreateContext(WorkerCapability capability = WorkerCapability.Fast)
    {
        return new WorkerContext
        {
            WorkerId = "Processor-1",
            StageId = StageId.Stage2,
            Capability = capability,
            WorkerInfo = new WorkerInfo
            {
                WorkerId = "Processor-1",
                StageId = StageId.Stage2,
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
            MaxDelayMs = 1
        };
    }

    private static PipelineTask CreateTestTask()
    {
        return new PipelineTask
        {
            ComputationalRange = new ComputationalRange { Start = 1, End = 20 },
            Priority = TaskPriority.Medium,
            Status = TaskStatus.Pending
        };
    }

    [Fact]
    public async Task ExecuteAsync_WhenNoTaskAvailable_ShouldReturnWithoutProcessing()
    {
        // Arrange
        ProcessTaskAction action = new ProcessTaskAction();
        WorkerContext context = this.CreateContext();
        
        this.orchestratorMock.Setup(o => o.RequestTaskAsync(It.IsAny<string>()))
            .ReturnsAsync((PipelineTask?)null);

        // Act
        await action.ExecuteAsync(context, CancellationToken.None);

        // Assert
        this.orchestratorMock.Verify(o => o.UpdateWorkerBusyStatusAsync(It.IsAny<string>(), true), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_WhenTaskAvailable_ShouldMarkWorkerBusy()
    {
        // Arrange
        ProcessTaskAction action = new ProcessTaskAction();
        WorkerContext context = this.CreateContext();
        PipelineTask task = CreateTestTask();
        
        this.orchestratorMock.Setup(o => o.RequestTaskAsync(It.IsAny<string>())).ReturnsAsync(task);
        this.orchestratorMock.Setup(o => o.WriteToOutputQueueAsync(
            It.IsAny<PipelineTask>(), 
            It.IsAny<StageId>(), 
            It.IsAny<int>(),
            It.IsAny<CancellationToken>())).ReturnsAsync(true);

        // Act
        await action.ExecuteAsync(context, CancellationToken.None);

        // Assert
        this.orchestratorMock.Verify(o => o.UpdateWorkerBusyStatusAsync(context.WorkerId, true), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_WhenTaskCompleted_ShouldMarkWorkerIdle()
    {
        // Arrange
        ProcessTaskAction action = new ProcessTaskAction();
        WorkerContext context = this.CreateContext();
        PipelineTask task = CreateTestTask();
        
        this.orchestratorMock.Setup(o => o.RequestTaskAsync(It.IsAny<string>())).ReturnsAsync(task);
        this.orchestratorMock.Setup(o => o.WriteToOutputQueueAsync(
            It.IsAny<PipelineTask>(), 
            It.IsAny<StageId>(), 
            It.IsAny<int>(),
            It.IsAny<CancellationToken>())).ReturnsAsync(true);

        // Act
        await action.ExecuteAsync(context, CancellationToken.None);

        // Assert
        this.orchestratorMock.Verify(o => o.UpdateWorkerBusyStatusAsync(context.WorkerId, false), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_WhenTaskProcessed_ShouldAssignWorkerToTask()
    {
        // Arrange
        ProcessTaskAction action = new ProcessTaskAction();
        WorkerContext context = this.CreateContext();
        PipelineTask task = CreateTestTask();
        
        this.orchestratorMock.Setup(o => o.RequestTaskAsync(It.IsAny<string>())).ReturnsAsync(task);
        this.orchestratorMock.Setup(o => o.WriteToOutputQueueAsync(
            It.IsAny<PipelineTask>(), 
            It.IsAny<StageId>(), 
            It.IsAny<int>(),
            It.IsAny<CancellationToken>())).ReturnsAsync(true);

        // Act
        await action.ExecuteAsync(context, CancellationToken.None);

        // Assert
        task.AssignedWorkerId.Should().Be(context.WorkerId);
        task.AssignedAt.Should().NotBeNull();
    }

    [Fact]
    public async Task ExecuteAsync_WhenTaskSuccessful_ShouldFindPrimes()
    {
        // Arrange
        ProcessTaskAction action = new ProcessTaskAction();
        WorkerContext context = this.CreateContext();
        PipelineTask task = CreateTestTask();
        
        this.orchestratorMock.Setup(o => o.RequestTaskAsync(It.IsAny<string>())).ReturnsAsync(task);
        this.orchestratorMock.Setup(o => o.WriteToOutputQueueAsync(
            It.IsAny<PipelineTask>(), 
            It.IsAny<StageId>(), 
            It.IsAny<int>(),
            It.IsAny<CancellationToken>())).ReturnsAsync(true);

        // Act
        await action.ExecuteAsync(context, CancellationToken.None);

        // Assert
        task.Result.Should().NotBeNull();
        task.Result!.PrimeCount.Should().BeGreaterThan(0);
        // Primes in range 1-20: 2, 3, 5, 7, 11, 13, 17, 19
        task.Result.Primes.Should().Contain(new[] { 2, 3, 5, 7 });
    }

    [Fact]
    public async Task ExecuteAsync_WhenTaskSuccessful_ShouldMarkStatusCompleted()
    {
        // Arrange
        ProcessTaskAction action = new ProcessTaskAction();
        WorkerContext context = this.CreateContext();
        PipelineTask task = CreateTestTask();
        
        this.orchestratorMock.Setup(o => o.RequestTaskAsync(It.IsAny<string>())).ReturnsAsync(task);
        this.orchestratorMock.Setup(o => o.WriteToOutputQueueAsync(
            It.IsAny<PipelineTask>(), 
            It.IsAny<StageId>(), 
            It.IsAny<int>(),
            It.IsAny<CancellationToken>())).ReturnsAsync(true);

        // Act
        await action.ExecuteAsync(context, CancellationToken.None);

        // Assert
        task.Status.Should().Be(TaskStatus.Completed);
        task.CompletedAt.Should().NotBeNull();
    }

    [Fact]
    public async Task ExecuteAsync_WhenTaskSuccessful_ShouldRecordThroughput()
    {
        // Arrange
        ProcessTaskAction action = new ProcessTaskAction();
        WorkerContext context = this.CreateContext();
        PipelineTask task = CreateTestTask();
        
        this.orchestratorMock.Setup(o => o.RequestTaskAsync(It.IsAny<string>())).ReturnsAsync(task);
        this.orchestratorMock.Setup(o => o.WriteToOutputQueueAsync(
            It.IsAny<PipelineTask>(), 
            It.IsAny<StageId>(), 
            It.IsAny<int>(),
            It.IsAny<CancellationToken>())).ReturnsAsync(true);

        // Act
        await action.ExecuteAsync(context, CancellationToken.None);

        // Assert
        this.metricsCollectorMock.Verify(m => m.RecordThroughput(StageId.Stage2, 1), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_WhenTaskSuccessful_ShouldWriteToOutputQueue()
    {
        // Arrange
        ProcessTaskAction action = new ProcessTaskAction();
        WorkerContext context = this.CreateContext();
        PipelineTask task = CreateTestTask();
        
        this.orchestratorMock.Setup(o => o.RequestTaskAsync(It.IsAny<string>())).ReturnsAsync(task);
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
            StageId.Stage2, 
            It.IsAny<int>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_WhenTaskSuccessful_ShouldIncrementTasksCompleted()
    {
        // Arrange
        ProcessTaskAction action = new ProcessTaskAction();
        WorkerContext context = this.CreateContext();
        PipelineTask task = CreateTestTask();
        int initialCount = context.WorkerInfo.TasksCompletedCount;
        
        this.orchestratorMock.Setup(o => o.RequestTaskAsync(It.IsAny<string>())).ReturnsAsync(task);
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
    public async Task ExecuteAsync_WhenQueueWriteFails_ShouldMarkWorkerDegraded()
    {
        // Arrange
        ProcessTaskAction action = new ProcessTaskAction();
        WorkerContext context = this.CreateContext();
        PipelineTask task = CreateTestTask();
        
        this.orchestratorMock.Setup(o => o.RequestTaskAsync(It.IsAny<string>())).ReturnsAsync(task);
        this.orchestratorMock.Setup(o => o.WriteToOutputQueueAsync(
            It.IsAny<PipelineTask>(), 
            It.IsAny<StageId>(), 
            It.IsAny<int>(),
            It.IsAny<CancellationToken>())).ReturnsAsync(false); // Queue write fails

        // Act
        await action.ExecuteAsync(context, CancellationToken.None);

        // Assert
        this.healthMonitorMock.Verify(h => h.UpdateHealthStatusAsync(
            context.WorkerId,
            HealthState.Degraded,
            CircuitBreakerState.HalfOpen), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_WhenTaskFailsOnce_ShouldMarkWorkerDegraded()
    {
        // Arrange
        ProcessTaskAction action = new ProcessTaskAction();
        PipelineConfig configWithFailure = CreateTestConfig();
        configWithFailure.Health.WorkerFailureProbability = 1.0; // Always fail
        
        WorkerContext context = new WorkerContext
        {
            WorkerId = "Processor-1",
            StageId = StageId.Stage2,
            Capability = WorkerCapability.Fast,
            WorkerInfo = new WorkerInfo
            {
                WorkerId = "Processor-1",
                StageId = StageId.Stage2,
                HealthStatus = new HealthStatus { State = HealthState.Healthy }
            },
            Orchestrator = this.orchestratorMock.Object,
            HealthMonitor = this.healthMonitorMock.Object,
            MetricsCollector = this.metricsCollectorMock.Object,
            Config = configWithFailure,
            Logger = this.loggerMock.Object,
            Random = new Random(42),
            RetryPipeline = ResiliencePipeline.Empty,
            MinDelayMs = 0,
            MaxDelayMs = 1
        };
        
        PipelineTask task = CreateTestTask();
        this.orchestratorMock.Setup(o => o.RequestTaskAsync(It.IsAny<string>())).ReturnsAsync(task);

        // Act
        await action.ExecuteAsync(context, CancellationToken.None);

        // Assert
        this.healthMonitorMock.Verify(h => h.UpdateHealthStatusAsync(
            context.WorkerId,
            HealthState.Degraded,
            CircuitBreakerState.HalfOpen), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_WhenTaskFails_ShouldIncrementErrorCount()
    {
        // Arrange
        ProcessTaskAction action = new ProcessTaskAction();
        PipelineConfig configWithFailure = CreateTestConfig();
        configWithFailure.Health.WorkerFailureProbability = 1.0;
        
        WorkerContext context = new WorkerContext
        {
            WorkerId = "Processor-1",
            StageId = StageId.Stage2,
            Capability = WorkerCapability.Fast,
            WorkerInfo = new WorkerInfo
            {
                WorkerId = "Processor-1",
                StageId = StageId.Stage2,
                HealthStatus = new HealthStatus { State = HealthState.Healthy }
            },
            Orchestrator = this.orchestratorMock.Object,
            HealthMonitor = this.healthMonitorMock.Object,
            MetricsCollector = this.metricsCollectorMock.Object,
            Config = configWithFailure,
            Logger = this.loggerMock.Object,
            Random = new Random(42),
            RetryPipeline = ResiliencePipeline.Empty,
            MinDelayMs = 0,
            MaxDelayMs = 1
        };
        
        PipelineTask task = CreateTestTask();
        int initialErrorCount = context.WorkerInfo.TotalErrorCount;
        this.orchestratorMock.Setup(o => o.RequestTaskAsync(It.IsAny<string>())).ReturnsAsync(task);

        // Act
        await action.ExecuteAsync(context, CancellationToken.None);

        // Assert
        context.WorkerInfo.TotalErrorCount.Should().Be(initialErrorCount + 1);
    }

    [Fact]
    public async Task ExecuteAsync_WhenTaskFails_ShouldRequeueTask()
    {
        // Arrange
        ProcessTaskAction action = new ProcessTaskAction();
        PipelineConfig configWithFailure = CreateTestConfig();
        configWithFailure.Health.WorkerFailureProbability = 1.0;
        
        WorkerContext context = new WorkerContext
        {
            WorkerId = "Processor-1",
            StageId = StageId.Stage2,
            Capability = WorkerCapability.Fast,
            WorkerInfo = new WorkerInfo
            {
                WorkerId = "Processor-1",
                StageId = StageId.Stage2,
                HealthStatus = new HealthStatus { State = HealthState.Healthy }
            },
            Orchestrator = this.orchestratorMock.Object,
            HealthMonitor = this.healthMonitorMock.Object,
            MetricsCollector = this.metricsCollectorMock.Object,
            Config = configWithFailure,
            Logger = this.loggerMock.Object,
            Random = new Random(42),
            RetryPipeline = ResiliencePipeline.Empty,
            MinDelayMs = 0,
            MaxDelayMs = 1
        };
        
        PipelineTask task = CreateTestTask();
        this.orchestratorMock.Setup(o => o.RequestTaskAsync(It.IsAny<string>())).ReturnsAsync(task);

        // Act
        await action.ExecuteAsync(context, CancellationToken.None);

        // Assert - task should be requeued (retry count < max retries)
        this.orchestratorMock.Verify(o => o.EnqueueTaskAsync(task, StageId.Stage2), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_WhenTaskExceedsMaxRetries_ShouldAddToDeadLetterQueue()
    {
        // Arrange
        ProcessTaskAction action = new ProcessTaskAction();
        PipelineConfig configWithFailure = CreateTestConfig();
        configWithFailure.Health.WorkerFailureProbability = 1.0;
        
        WorkerContext context = new WorkerContext
        {
            WorkerId = "Processor-1",
            StageId = StageId.Stage2,
            Capability = WorkerCapability.Fast,
            WorkerInfo = new WorkerInfo
            {
                WorkerId = "Processor-1",
                StageId = StageId.Stage2,
                HealthStatus = new HealthStatus { State = HealthState.Healthy }
            },
            Orchestrator = this.orchestratorMock.Object,
            HealthMonitor = this.healthMonitorMock.Object,
            MetricsCollector = this.metricsCollectorMock.Object,
            Config = configWithFailure,
            Logger = this.loggerMock.Object,
            Random = new Random(42),
            RetryPipeline = ResiliencePipeline.Empty,
            MinDelayMs = 0,
            MaxDelayMs = 1
        };
        
        PipelineTask task = CreateTestTask();
        task.RetryCount = configWithFailure.Tasks.MaxTaskRetries; // Already at max retries
        this.orchestratorMock.Setup(o => o.RequestTaskAsync(It.IsAny<string>())).ReturnsAsync(task);

        // Act
        await action.ExecuteAsync(context, CancellationToken.None);

        // Assert
        this.orchestratorMock.Verify(o => o.AddToDeadLetterQueueAsync(task), Times.Once);
        this.orchestratorMock.Verify(o => o.EnqueueTaskAsync(It.IsAny<PipelineTask>(), It.IsAny<StageId>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_WhenCancelled_ShouldThrowOperationCanceledException()
    {
        // Arrange
        ProcessTaskAction action = new ProcessTaskAction();
        WorkerContext context = this.CreateContext();
        PipelineTask task = new PipelineTask
        {
            ComputationalRange = new ComputationalRange { Start = 1, End = 1000000 }, // Large range
            Priority = TaskPriority.Medium,
            Status = TaskStatus.Pending
        };
        
        this.orchestratorMock.Setup(o => o.RequestTaskAsync(It.IsAny<string>())).ReturnsAsync(task);

        using CancellationTokenSource cts = new CancellationTokenSource();
        cts.Cancel(); // Cancel immediately

        // Act & Assert
        await Assert.ThrowsAsync<OperationCanceledException>(
            () => action.ExecuteAsync(context, cts.Token));
    }

    [Fact]
    public async Task ExecuteAsync_WithSlowWorker_ShouldStillComplete()
    {
        // Arrange
        ProcessTaskAction action = new ProcessTaskAction();
        WorkerContext context = new WorkerContext
        {
            WorkerId = "Processor-1",
            StageId = StageId.Stage2,
            Capability = WorkerCapability.Slow,
            WorkerInfo = new WorkerInfo
            {
                WorkerId = "Processor-1",
                StageId = StageId.Stage2,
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
            ComputationalRange = new ComputationalRange { Start = 1, End = 10 }, // Small range
            Priority = TaskPriority.Medium,
            Status = TaskStatus.Pending
        };
        
        this.orchestratorMock.Setup(o => o.RequestTaskAsync(It.IsAny<string>())).ReturnsAsync(task);
        this.orchestratorMock.Setup(o => o.WriteToOutputQueueAsync(
            It.IsAny<PipelineTask>(), 
            It.IsAny<StageId>(), 
            It.IsAny<int>(),
            It.IsAny<CancellationToken>())).ReturnsAsync(true);

        // Act
        await action.ExecuteAsync(context, CancellationToken.None);

        // Assert
        task.Status.Should().Be(TaskStatus.Completed);
        task.Result.Should().NotBeNull();
    }
}
