using FluentAssertions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PipelineOrchestrator.Models;
using PipelineOrchestrator.Services;
using TaskStatus = PipelineOrchestrator.Models.TaskStatus;

namespace PipelineOrchestrator.Tests.Integration;

/// <summary>
/// Integration tests for end-to-end pipeline flow.
/// Tests the complete task flow from generation through processing to aggregation.
/// </summary>
public class PipelineFlowTests : IDisposable
{
    private readonly PipelineConfig config;
    private readonly PipelineOrchestratorService orchestrator;
    private bool disposed;

    public PipelineFlowTests()
    {
        this.config = CreateTestConfig();
        Microsoft.Extensions.Logging.ILogger<PipelineOrchestratorService> logger = 
            new LoggerFactory().CreateLogger<PipelineOrchestratorService>();
        this.orchestrator = new PipelineOrchestratorService(Options.Create(this.config), logger);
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
                    FastWorkerCount = 2,
                    OutputQueueCapacity = 10
                },
                new StageConfig
                {
                    StageNumber = 3,
                    StageName = "Aggregator",
                    ActionName = WorkerActionNames.Fibonacci,
                    FastWorkerCount = 1,
                    OutputQueueCapacity = 20
                }
            },
            Queue = new QueueConfig 
            { 
                QueueWriteTimeoutMs = 1000,
                InterStageTransferDelayMs = 0
            },
            Tasks = new TaskConfig
            {
                MaxTaskRetries = 3,
                MaxPrimesCalculated = 100,
                MaxPrimesStored = 10
            },
            Health = new HealthConfig(),
            Monitoring = new MonitoringConfig { MaxRecentEvents = 100 },
            General = new GeneralConfig
            {
                DequeueTimeoutSeconds = 1,
                ShutdownDrainMaxWaitSeconds = 5,
                ShutdownDrainPollIntervalMs = 100,
                ConnectionTaskTimeoutSeconds = 5,
                ErrorDelayMs = 10
            }
        };
    }

    public void Dispose()
    {
        if (!this.disposed)
        {
            this.orchestrator.StopAsync(CancellationToken.None).GetAwaiter().GetResult();
            this.disposed = true;
        }
        GC.SuppressFinalize(this);
    }

    [Fact]
    public async Task Pipeline_WhenStarted_ShouldBeInRunningState()
    {
        // Arrange & Act
        await this.orchestrator.StartAsync(CancellationToken.None);

        // Assert
        this.orchestrator.GetPipelineState().Should().Be(PipelineState.Running);
    }

    [Fact]
    public async Task Pipeline_WhenStopped_ShouldBeInStoppedState()
    {
        // Arrange
        await this.orchestrator.StartAsync(CancellationToken.None);

        // Act
        await this.orchestrator.ShutdownPipelineAsync(CancellationToken.None);

        // Assert
        this.orchestrator.GetPipelineState().Should().Be(PipelineState.Stopped);
    }

    [Fact]
    public async Task Worker_CanRegisterAndDeregister()
    {
        // Arrange
        await this.orchestrator.StartAsync(CancellationToken.None);
        WorkerInfo worker = new WorkerInfo
        {
            WorkerId = "test-worker-1",
            StageId = StageId.Stage1,
            HealthStatus = new HealthStatus { State = HealthState.Healthy }
        };

        // Act - Register
        await this.orchestrator.RegisterWorkerAsync(worker);
        WorkerInfo? registeredWorker = await this.orchestrator.GetWorkerAsync("test-worker-1");

        // Assert - Registered
        registeredWorker.Should().NotBeNull();
        registeredWorker!.WorkerId.Should().Be("test-worker-1");

        // Act - Deregister
        await this.orchestrator.DeregisterWorkerAsync("test-worker-1");
        WorkerInfo? deregisteredWorker = await this.orchestrator.GetWorkerAsync("test-worker-1");

        // Assert - Deregistered
        deregisteredWorker.Should().BeNull();
    }

    [Fact]
    public async Task Task_CanBeEnqueuedAndDequeued()
    {
        // Arrange
        await this.orchestrator.StartAsync(CancellationToken.None);
        PipelineTask task = new PipelineTask
        {
            ComputationalRange = new ComputationalRange { Start = 1, End = 100 },
            Priority = TaskPriority.Medium,
            Status = TaskStatus.Pending
        };

        // Act
        await this.orchestrator.EnqueueTaskAsync(task, StageId.Stage2);
        PipelineTask? dequeuedTask = await this.orchestrator.DequeueTaskAsync(StageId.Stage2);

        // Assert
        dequeuedTask.Should().NotBeNull();
        dequeuedTask!.TaskId.Should().Be(task.TaskId);
    }

    [Fact]
    public async Task Task_FlowsThroughStages()
    {
        // Arrange
        await this.orchestrator.StartAsync(CancellationToken.None);
        PipelineTask task = new PipelineTask
        {
            ComputationalRange = new ComputationalRange { Start = 1, End = 100 },
            Priority = TaskPriority.Medium,
            Status = TaskStatus.Completed
        };

        // Act - Write to Stage 1 output (simulating generator completion)
        await this.orchestrator.WriteToOutputQueueAsync(task, StageId.Stage1, CancellationToken.None);
        
        // Wait for transfer (Stage 1 output -> Stage 2 input)
        await Task.Delay(100);
        
        // Try to dequeue from Stage 2
        PipelineTask? dequeuedTask = await this.orchestrator.DequeueTaskAsync(StageId.Stage2);

        // Assert
        dequeuedTask.Should().NotBeNull();
        dequeuedTask!.TaskId.Should().Be(task.TaskId);
    }

    [Fact]
    public async Task Stage_ReturnsCorrectWorkerCount()
    {
        // Arrange
        await this.orchestrator.StartAsync(CancellationToken.None);
        
        WorkerInfo worker1 = new WorkerInfo
        {
            WorkerId = "worker-1",
            StageId = StageId.Stage2,
            HealthStatus = new HealthStatus { State = HealthState.Healthy }
        };
        WorkerInfo worker2 = new WorkerInfo
        {
            WorkerId = "worker-2",
            StageId = StageId.Stage2,
            HealthStatus = new HealthStatus { State = HealthState.Healthy }
        };
        
        await this.orchestrator.RegisterWorkerAsync(worker1);
        await this.orchestrator.RegisterWorkerAsync(worker2);

        // Act
        PipelineStage? stage = await this.orchestrator.GetStageAsync(StageId.Stage2);

        // Assert
        stage.Should().NotBeNull();
        stage!.WorkerCount.Should().Be(2);
    }

    [Fact]
    public async Task HighPriorityTask_ShouldBeAssignedToFastWorker()
    {
        // Arrange
        await this.orchestrator.StartAsync(CancellationToken.None);
        
        WorkerInfo fastWorker = new WorkerInfo
        {
            WorkerId = "fast-worker",
            StageId = StageId.Stage2,
            CapabilityLevel = WorkerCapability.Fast,
            HealthStatus = new HealthStatus { State = HealthState.Healthy }
        };
        WorkerInfo slowWorker = new WorkerInfo
        {
            WorkerId = "slow-worker",
            StageId = StageId.Stage2,
            CapabilityLevel = WorkerCapability.Slow,
            HealthStatus = new HealthStatus { State = HealthState.Healthy }
        };
        
        await this.orchestrator.RegisterWorkerAsync(fastWorker);
        await this.orchestrator.RegisterWorkerAsync(slowWorker);
        
        PipelineTask task = new PipelineTask
        {
            ComputationalRange = new ComputationalRange { Start = 1, End = 100 },
            Priority = TaskPriority.High,
            Status = TaskStatus.Pending
        };
        
        await this.orchestrator.EnqueueTaskAsync(task, StageId.Stage2);

        // Act - Fast worker should get the task
        PipelineTask? assignedTask = await this.orchestrator.RequestTaskAsync("fast-worker");

        // Assert
        assignedTask.Should().NotBeNull();
    }

    [Fact]
    public async Task UnhealthyWorker_ShouldNotReceiveTasks()
    {
        // Arrange
        await this.orchestrator.StartAsync(CancellationToken.None);
        
        WorkerInfo unhealthyWorker = new WorkerInfo
        {
            WorkerId = "unhealthy-worker",
            StageId = StageId.Stage2,
            HealthStatus = new HealthStatus { State = HealthState.Unhealthy }
        };
        
        await this.orchestrator.RegisterWorkerAsync(unhealthyWorker);
        
        PipelineTask task = new PipelineTask
        {
            ComputationalRange = new ComputationalRange { Start = 1, End = 100 },
            Priority = TaskPriority.Medium,
            Status = TaskStatus.Pending
        };
        
        await this.orchestrator.EnqueueTaskAsync(task, StageId.Stage2);

        // Act
        PipelineTask? assignedTask = await this.orchestrator.RequestTaskAsync("unhealthy-worker");

        // Assert
        assignedTask.Should().BeNull();
    }

    [Fact]
    public async Task Task_CanBeAddedToDeadLetterQueue()
    {
        // Arrange
        await this.orchestrator.StartAsync(CancellationToken.None);
        
        PipelineTask failedTask = new PipelineTask
        {
            ComputationalRange = new ComputationalRange { Start = 1, End = 100 },
            Priority = TaskPriority.Medium,
            Status = TaskStatus.Failed,
            RetryCount = 3
        };

        // Act & Assert - Should not throw
        Func<Task> act = () => this.orchestrator.AddToDeadLetterQueueAsync(failedTask);
        await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task Events_AreRecordedAndRetrievable()
    {
        // Arrange
        await this.orchestrator.StartAsync(CancellationToken.None);
        
        PipelineEvent evt = new PipelineEvent
        {
            EventType = EventType.TaskCompleted,
            Description = "Test event",
            Timestamp = DateTime.UtcNow
        };

        // Act
        await this.orchestrator.RecordEventAsync(evt);
        IEnumerable<PipelineEvent> events = await this.orchestrator.GetRecentEventsAsync(10);

        // Assert
        events.Should().Contain(e => e.Description == "Test event");
    }

    [Fact]
    public async Task WorkerHealth_CanBeUpdated()
    {
        // Arrange
        await this.orchestrator.StartAsync(CancellationToken.None);
        
        WorkerInfo worker = new WorkerInfo
        {
            WorkerId = "health-test-worker",
            StageId = StageId.Stage2,
            HealthStatus = new HealthStatus { State = HealthState.Healthy }
        };
        await this.orchestrator.RegisterWorkerAsync(worker);
        
        HealthStatus newStatus = new HealthStatus
        {
            State = HealthState.Degraded,
            CircuitBreakerState = CircuitBreakerState.HalfOpen
        };

        // Act
        await this.orchestrator.UpdateWorkerHealthAsync("health-test-worker", newStatus);
        WorkerInfo? updatedWorker = await this.orchestrator.GetWorkerAsync("health-test-worker");

        // Assert
        updatedWorker.Should().NotBeNull();
        updatedWorker!.HealthStatus.State.Should().Be(HealthState.Degraded);
    }

    [Fact]
    public async Task Pipeline_CanRestart()
    {
        // Arrange
        await this.orchestrator.StartAsync(CancellationToken.None);
        await this.orchestrator.ShutdownPipelineAsync(CancellationToken.None);
        this.orchestrator.GetPipelineState().Should().Be(PipelineState.Stopped);

        // Act
        await this.orchestrator.RestartPipelineAsync();

        // Assert
        this.orchestrator.GetPipelineState().Should().Be(PipelineState.Running);
    }

    [Fact]
    public async Task GetWorkersByStage_ReturnsOnlyWorkersForSpecifiedStage()
    {
        // Arrange
        await this.orchestrator.StartAsync(CancellationToken.None);
        
        WorkerInfo stage1Worker = new WorkerInfo
        {
            WorkerId = "stage1-worker",
            StageId = StageId.Stage1,
            HealthStatus = new HealthStatus()
        };
        WorkerInfo stage2Worker = new WorkerInfo
        {
            WorkerId = "stage2-worker",
            StageId = StageId.Stage2,
            HealthStatus = new HealthStatus()
        };
        
        await this.orchestrator.RegisterWorkerAsync(stage1Worker);
        await this.orchestrator.RegisterWorkerAsync(stage2Worker);

        // Act
        IEnumerable<WorkerInfo> stage2Workers = await this.orchestrator.GetWorkersByStageAsync(StageId.Stage2);

        // Assert
        stage2Workers.Should().HaveCount(1);
        stage2Workers.First().WorkerId.Should().Be("stage2-worker");
    }

    [Fact]
    public async Task WriteToOutputQueue_WithTimeout_ReturnsTrueWhenSuccessful()
    {
        // Arrange
        await this.orchestrator.StartAsync(CancellationToken.None);
        
        PipelineTask task = new PipelineTask
        {
            ComputationalRange = new ComputationalRange { Start = 1, End = 100 },
            Priority = TaskPriority.Medium,
            Status = TaskStatus.Completed
        };

        // Act
        bool result = await this.orchestrator.WriteToOutputQueueAsync(
            task, 
            StageId.Stage1, 
            1000, 
            CancellationToken.None);

        // Assert
        result.Should().BeTrue();
    }
}
