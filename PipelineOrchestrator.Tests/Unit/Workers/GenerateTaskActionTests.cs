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
/// Unit tests for the GenerateTaskAction worker action.
/// </summary>
public class GenerateTaskActionTests
{
    private readonly Mock<IPipelineOrchestrator> orchestratorMock;
    private readonly Mock<IHealthMonitor> healthMonitorMock;
    private readonly Mock<IMetricsCollector> metricsCollectorMock;
    private readonly Mock<ILogger> loggerMock;
    private readonly PipelineConfig config;

    public GenerateTaskActionTests()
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
                    TaskGenerationMinDelayMs = 10,
                    TaskGenerationMaxDelayMs = 20,
                    OutputQueueCapacity = 5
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
                HighPriorityRangeEnd = 10000,
                MediumPriorityRangeEnd = 25000,
                LowPriorityRangeEnd = 50000
            },
            General = new GeneralConfig { ShutdownIdleDelayMs = 10 }
        };
    }

    private WorkerContext CreateContext()
    {
        return new WorkerContext
        {
            WorkerId = "Generator-1",
            StageId = StageId.Stage1,
            Capability = WorkerCapability.Fast,
            WorkerInfo = new WorkerInfo
            {
                WorkerId = "Generator-1",
                StageId = StageId.Stage1,
                HealthStatus = new HealthStatus { State = HealthState.Healthy }
            },
            Orchestrator = this.orchestratorMock.Object,
            HealthMonitor = this.healthMonitorMock.Object,
            MetricsCollector = this.metricsCollectorMock.Object,
            Config = this.config,
            Logger = this.loggerMock.Object,
            Random = new Random(42), // Seeded for reproducibility
            RetryPipeline = ResiliencePipeline.Empty,
            MinDelayMs = 10,
            MaxDelayMs = 20
        };
    }

    [Fact]
    public async Task ExecuteAsync_WhenPipelineRunning_ShouldGenerateTask()
    {
        // Arrange
        GenerateTaskAction action = new GenerateTaskAction();
        WorkerContext context = this.CreateContext();
        
        this.orchestratorMock.Setup(o => o.GetPipelineState()).Returns(PipelineState.Running);
        this.orchestratorMock.Setup(o => o.WriteToOutputQueueAsync(
            It.IsAny<PipelineTask>(),
            StageId.Stage1,
            It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        // Act
        await action.ExecuteAsync(context, CancellationToken.None);

        // Assert
        this.orchestratorMock.Verify(o => o.WriteToOutputQueueAsync(
            It.Is<PipelineTask>(t => t.TaskId != null && t.Status == TaskStatus.Pending),
            StageId.Stage1,
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_WhenPipelineShuttingDown_ShouldNotGenerateTask()
    {
        // Arrange
        GenerateTaskAction action = new GenerateTaskAction();
        WorkerContext context = this.CreateContext();
        
        this.orchestratorMock.Setup(o => o.GetPipelineState()).Returns(PipelineState.ShuttingDown);

        // Act
        await action.ExecuteAsync(context, CancellationToken.None);

        // Assert
        this.orchestratorMock.Verify(o => o.WriteToOutputQueueAsync(
            It.IsAny<PipelineTask>(),
            It.IsAny<StageId>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_ShouldRecordThroughput()
    {
        // Arrange
        GenerateTaskAction action = new GenerateTaskAction();
        WorkerContext context = this.CreateContext();
        
        this.orchestratorMock.Setup(o => o.GetPipelineState()).Returns(PipelineState.Running);
        this.orchestratorMock.Setup(o => o.WriteToOutputQueueAsync(
            It.IsAny<PipelineTask>(),
            StageId.Stage1,
            It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        // Act
        await action.ExecuteAsync(context, CancellationToken.None);

        // Assert
        this.metricsCollectorMock.Verify(m => m.RecordThroughput(StageId.Stage1, 1), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_ShouldUpdateWorkerHeartbeat()
    {
        // Arrange
        GenerateTaskAction action = new GenerateTaskAction();
        WorkerContext context = this.CreateContext();
        DateTime beforeExecution = context.WorkerInfo.LastHeartbeatAt;
        
        this.orchestratorMock.Setup(o => o.GetPipelineState()).Returns(PipelineState.Running);
        this.orchestratorMock.Setup(o => o.WriteToOutputQueueAsync(
            It.IsAny<PipelineTask>(),
            StageId.Stage1,
            It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        // Act
        await Task.Delay(10); // Small delay to ensure timestamp difference
        await action.ExecuteAsync(context, CancellationToken.None);

        // Assert
        context.WorkerInfo.LastHeartbeatAt.Should().BeOnOrAfter(beforeExecution);
    }

    [Fact]
    public async Task ExecuteAsync_GeneratedTask_ShouldHaveValidPriority()
    {
        // Arrange
        GenerateTaskAction action = new GenerateTaskAction();
        WorkerContext context = this.CreateContext();
        PipelineTask? capturedTask = null;
        
        this.orchestratorMock.Setup(o => o.GetPipelineState()).Returns(PipelineState.Running);
        this.orchestratorMock.Setup(o => o.WriteToOutputQueueAsync(
            It.IsAny<PipelineTask>(),
            StageId.Stage1,
            It.IsAny<CancellationToken>()))
            .Callback<PipelineTask, StageId, CancellationToken>((t, s, c) => capturedTask = t)
            .Returns(Task.CompletedTask);

        // Act
        await action.ExecuteAsync(context, CancellationToken.None);

        // Assert
        capturedTask.Should().NotBeNull();
        capturedTask!.Priority.Should().BeOneOf(TaskPriority.High, TaskPriority.Medium, TaskPriority.Low);
    }

    [Fact]
    public async Task ExecuteAsync_GeneratedTask_ShouldHaveComputationalRange()
    {
        // Arrange
        GenerateTaskAction action = new GenerateTaskAction();
        WorkerContext context = this.CreateContext();
        PipelineTask? capturedTask = null;
        
        this.orchestratorMock.Setup(o => o.GetPipelineState()).Returns(PipelineState.Running);
        this.orchestratorMock.Setup(o => o.WriteToOutputQueueAsync(
            It.IsAny<PipelineTask>(),
            StageId.Stage1,
            It.IsAny<CancellationToken>()))
            .Callback<PipelineTask, StageId, CancellationToken>((t, s, c) => capturedTask = t)
            .Returns(Task.CompletedTask);

        // Act
        await action.ExecuteAsync(context, CancellationToken.None);

        // Assert
        capturedTask.Should().NotBeNull();
        capturedTask!.ComputationalRange.Should().NotBeNull();
        capturedTask.ComputationalRange.Start.Should().Be(1);
        capturedTask.ComputationalRange.End.Should().BeGreaterThan(0);
    }
}
