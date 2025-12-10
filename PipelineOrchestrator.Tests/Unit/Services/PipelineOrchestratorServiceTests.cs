using FluentAssertions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using PipelineOrchestrator.Models;
using PipelineOrchestrator.Services;

namespace PipelineOrchestrator.Tests.Unit.Services;

/// <summary>
/// Unit tests for the PipelineOrchestratorService.
/// </summary>
public class PipelineOrchestratorServiceTests
{
    private readonly Mock<ILogger<PipelineOrchestratorService>> loggerMock;
    private readonly PipelineConfig config;
    private readonly IOptions<PipelineConfig> configOptions;

    public PipelineOrchestratorServiceTests()
    {
        this.loggerMock = new Mock<ILogger<PipelineOrchestratorService>>();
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
                    SlowWorkerCount = 0,
                    OutputQueueCapacity = 5
                },
                new StageConfig
                {
                    StageNumber = 2,
                    StageName = "Processor",
                    ActionName = WorkerActionNames.Prime,
                    FastWorkerCount = 2,
                    SlowWorkerCount = 2,
                    OutputQueueCapacity = 20
                },
                new StageConfig
                {
                    StageNumber = 3,
                    StageName = "Aggregator",
                    ActionName = WorkerActionNames.Fibonacci,
                    FastWorkerCount = 2,
                    SlowWorkerCount = 0,
                    OutputQueueCapacity = 20
                }
            },
            Queue = new QueueConfig
            {
                BackpressureThreshold = 10,
                BackpressureResumeThreshold = 5,
                InterStageTransferDelayMs = 0,
                QueueWriteTimeoutMs = 5000
            },
            Health = new HealthConfig
            {
                HealthCheckIntervalMs = 5000,
                WorkerFailureProbability = 0.1
            },
            Tasks = new TaskConfig
            {
                MaxTaskRetries = 3,
                HighPriorityRangeEnd = 10000
            },
            Monitoring = new MonitoringConfig
            {
                MaxRecentEvents = 30
            },
            General = new GeneralConfig
            {
                ErrorDelayMs = 100,
                DequeueTimeoutSeconds = 1,
                ConnectionTaskTimeoutSeconds = 5
            }
        };
    }

    private PipelineOrchestratorService CreateService()
    {
        return new PipelineOrchestratorService(this.configOptions, this.loggerMock.Object);
    }

    [Fact]
    public void Constructor_ShouldInitializeWithRunningState()
    {
        // Arrange & Act
        PipelineOrchestratorService service = this.CreateService();

        // Assert
        service.GetPipelineState().Should().Be(PipelineState.Running);
    }

    [Fact]
    public async Task RegisterWorkerAsync_ShouldAddWorker()
    {
        // Arrange
        PipelineOrchestratorService service = this.CreateService();
        WorkerInfo worker = new WorkerInfo
        {
            WorkerId = "Worker-1",
            StageId = StageId.Stage1,
            CapabilityLevel = WorkerCapability.Fast
        };

        // Act
        await service.RegisterWorkerAsync(worker);

        // Assert
        WorkerInfo? retrieved = await service.GetWorkerAsync("Worker-1");
        retrieved.Should().NotBeNull();
        retrieved!.WorkerId.Should().Be("Worker-1");
    }

    [Fact]
    public async Task DeregisterWorkerAsync_ShouldRemoveWorker()
    {
        // Arrange
        PipelineOrchestratorService service = this.CreateService();
        WorkerInfo worker = new WorkerInfo { WorkerId = "Worker-1", StageId = StageId.Stage1 };
        await service.RegisterWorkerAsync(worker);

        // Act
        await service.DeregisterWorkerAsync("Worker-1");

        // Assert
        WorkerInfo? retrieved = await service.GetWorkerAsync("Worker-1");
        retrieved.Should().BeNull();
    }

    [Fact]
    public async Task GetWorkersByStageAsync_ShouldReturnOnlyWorkersInStage()
    {
        // Arrange
        PipelineOrchestratorService service = this.CreateService();
        await service.RegisterWorkerAsync(new WorkerInfo { WorkerId = "W1-S1", StageId = StageId.Stage1 });
        await service.RegisterWorkerAsync(new WorkerInfo { WorkerId = "W2-S1", StageId = StageId.Stage1 });
        await service.RegisterWorkerAsync(new WorkerInfo { WorkerId = "W1-S2", StageId = StageId.Stage2 });

        // Act
        IEnumerable<WorkerInfo> stage1Workers = await service.GetWorkersByStageAsync(StageId.Stage1);
        IEnumerable<WorkerInfo> stage2Workers = await service.GetWorkersByStageAsync(StageId.Stage2);

        // Assert
        stage1Workers.Should().HaveCount(2);
        stage2Workers.Should().HaveCount(1);
    }

    [Fact]
    public async Task GetWorkersAsync_ShouldReturnAllWorkers()
    {
        // Arrange
        PipelineOrchestratorService service = this.CreateService();
        await service.RegisterWorkerAsync(new WorkerInfo { WorkerId = "W1", StageId = StageId.Stage1 });
        await service.RegisterWorkerAsync(new WorkerInfo { WorkerId = "W2", StageId = StageId.Stage2 });
        await service.RegisterWorkerAsync(new WorkerInfo { WorkerId = "W3", StageId = StageId.Stage3 });

        // Act
        IEnumerable<WorkerInfo> workers = await service.GetWorkersAsync();

        // Assert
        workers.Should().HaveCount(3);
    }

    [Fact]
    public async Task EnqueueTaskAsync_ShouldAddTaskToQueue()
    {
        // Arrange
        PipelineOrchestratorService service = this.CreateService();
        PipelineTask task = new PipelineTask { TaskId = "Task-1", Priority = TaskPriority.High };

        // Act
        await service.EnqueueTaskAsync(task, StageId.Stage2);

        // Assert
        int queueDepth = await service.GetStage2QueueDepthAsync();
        queueDepth.Should().Be(1);
    }

    [Fact]
    public async Task DequeueTaskAsync_ShouldReturnTask()
    {
        // Arrange
        PipelineOrchestratorService service = this.CreateService();
        PipelineTask task = new PipelineTask { TaskId = "Task-1", Priority = TaskPriority.High };
        await service.EnqueueTaskAsync(task, StageId.Stage2);

        // Act
        PipelineTask? dequeued = await service.DequeueTaskAsync(StageId.Stage2);

        // Assert
        dequeued.Should().NotBeNull();
        dequeued!.TaskId.Should().Be("Task-1");
    }

    [Fact]
    public async Task DequeueTaskAsync_WhenQueueEmpty_ShouldReturnNull()
    {
        // Arrange
        PipelineOrchestratorService service = this.CreateService();

        // Act
        PipelineTask? dequeued = await service.DequeueTaskAsync(StageId.Stage2);

        // Assert
        dequeued.Should().BeNull();
    }

    [Fact]
    public async Task UpdateWorkerHealthAsync_ShouldUpdateWorkerHealthStatus()
    {
        // Arrange
        PipelineOrchestratorService service = this.CreateService();
        WorkerInfo worker = new WorkerInfo { WorkerId = "W1", StageId = StageId.Stage1 };
        await service.RegisterWorkerAsync(worker);

        HealthStatus newStatus = new HealthStatus
        {
            State = HealthState.Degraded,
            CircuitBreakerState = CircuitBreakerState.HalfOpen
        };

        // Act
        await service.UpdateWorkerHealthAsync("W1", newStatus);

        // Assert
        WorkerInfo? updated = await service.GetWorkerAsync("W1");
        updated.Should().NotBeNull();
        updated!.HealthStatus.State.Should().Be(HealthState.Degraded);
    }

    [Fact]
    public async Task RecordEventAsync_ShouldStoreEvent()
    {
        // Arrange
        PipelineOrchestratorService service = this.CreateService();
        PipelineEvent evt = new PipelineEvent
        {
            EventType = EventType.WorkerHealthChange,
            Description = "Worker W1 changed to Degraded"
        };

        // Act
        await service.RecordEventAsync(evt);

        // Assert
        IEnumerable<PipelineEvent> events = await service.GetRecentEventsAsync(10);
        events.Should().HaveCount(1);
    }

    [Fact]
    public async Task RecordEventAsync_ShouldLimitEventCount()
    {
        // Arrange
        PipelineOrchestratorService service = this.CreateService();
        int maxEvents = this.config.Monitoring.MaxRecentEvents;

        // Act - Add more events than the limit
        for (int i = 0; i < maxEvents + 10; i++)
        {
            await service.RecordEventAsync(new PipelineEvent { Description = $"Event {i}" });
        }

        // Assert
        IEnumerable<PipelineEvent> events = await service.GetRecentEventsAsync(100);
        events.Count().Should().BeLessOrEqualTo(maxEvents);
    }

    [Fact]
    public async Task GetStageAsync_ShouldReturnStageInfo()
    {
        // Arrange
        PipelineOrchestratorService service = this.CreateService();
        await service.RegisterWorkerAsync(new WorkerInfo { WorkerId = "W1", StageId = StageId.Stage1 });
        await service.RegisterWorkerAsync(new WorkerInfo { WorkerId = "W2", StageId = StageId.Stage1 });

        // Act
        PipelineStage? stage = await service.GetStageAsync(StageId.Stage1);

        // Assert
        stage.Should().NotBeNull();
        stage!.StageId.Should().Be(StageId.Stage1);
        stage.WorkerCount.Should().Be(2);
    }

    [Fact]
    public async Task AddToDeadLetterQueueAsync_ShouldAddFailedTask()
    {
        // Arrange
        PipelineOrchestratorService service = this.CreateService();
        PipelineTask failedTask = new PipelineTask
        {
            TaskId = "Failed-Task",
            RetryCount = 3,
            Status = PipelineOrchestrator.Models.TaskStatus.Failed
        };

        // Act & Assert (should not throw)
        Func<Task> act = async () => await service.AddToDeadLetterQueueAsync(failedTask);
        await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task UpdateWorkerBusyStatusAsync_ShouldClearCurrentTask()
    {
        // Arrange
        PipelineOrchestratorService service = this.CreateService();
        WorkerInfo worker = new WorkerInfo
        {
            WorkerId = "W1",
            StageId = StageId.Stage2,
            CurrentTask = new PipelineTask()
        };
        await service.RegisterWorkerAsync(worker);

        // Act
        await service.UpdateWorkerBusyStatusAsync("W1", false);

        // Assert
        WorkerInfo? updated = await service.GetWorkerAsync("W1");
        updated!.CurrentTask.Should().BeNull();
    }

    [Fact]
    public async Task WriteToOutputQueueAsync_ShouldWriteTask()
    {
        // Arrange
        PipelineOrchestratorService service = this.CreateService();
        PipelineTask task = new PipelineTask { TaskId = "Task-1" };

        // Act
        bool result = await service.WriteToOutputQueueAsync(
            task,
            StageId.Stage1,
            5000,
            CancellationToken.None);

        // Assert
        result.Should().BeTrue();
    }

    [Fact]
    public async Task RequestTaskAsync_WhenWorkerUnhealthy_ShouldReturnNull()
    {
        // Arrange
        PipelineOrchestratorService service = this.CreateService();
        WorkerInfo worker = new WorkerInfo
        {
            WorkerId = "W1",
            StageId = StageId.Stage2,
            HealthStatus = new HealthStatus { State = HealthState.Unhealthy }
        };
        await service.RegisterWorkerAsync(worker);
        await service.EnqueueTaskAsync(new PipelineTask(), StageId.Stage2);

        // Act
        PipelineTask? task = await service.RequestTaskAsync("W1");

        // Assert
        task.Should().BeNull();
    }

    [Fact]
    public async Task RequestTaskAsync_ForUnknownWorker_ShouldReturnNull()
    {
        // Arrange
        PipelineOrchestratorService service = this.CreateService();

        // Act
        PipelineTask? task = await service.RequestTaskAsync("UnknownWorker");

        // Assert
        task.Should().BeNull();
    }
}
