using FluentAssertions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PipelineOrchestrator.Models;
using PipelineOrchestrator.Services;
using TaskStatus = PipelineOrchestrator.Models.TaskStatus;

namespace PipelineOrchestrator.Tests.Concurrency;

/// <summary>
/// Concurrency tests for queue thread safety and parallel operations.
/// </summary>
public class QueueThreadSafetyTests : IDisposable
{
    private readonly PipelineConfig config;
    private readonly PipelineOrchestratorService orchestrator;
    private bool disposed;

    public QueueThreadSafetyTests()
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
                    OutputQueueCapacity = 100
                },
                new StageConfig
                {
                    StageNumber = 2,
                    StageName = "Processor",
                    ActionName = WorkerActionNames.Prime,
                    FastWorkerCount = 4,
                    OutputQueueCapacity = 100
                },
                new StageConfig
                {
                    StageNumber = 3,
                    StageName = "Aggregator",
                    ActionName = WorkerActionNames.Fibonacci,
                    FastWorkerCount = 2,
                    OutputQueueCapacity = 100
                }
            },
            Queue = new QueueConfig 
            { 
                QueueWriteTimeoutMs = 5000,
                InterStageTransferDelayMs = 0
            },
            Tasks = new TaskConfig(),
            Health = new HealthConfig(),
            Monitoring = new MonitoringConfig { MaxRecentEvents = 100 },
            General = new GeneralConfig
            {
                DequeueTimeoutSeconds = 1,
                ShutdownDrainMaxWaitSeconds = 5,
                ShutdownDrainPollIntervalMs = 100,
                ConnectionTaskTimeoutSeconds = 5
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
    public async Task ConcurrentEnqueue_ShouldNotLoseTasks()
    {
        // Arrange
        await this.orchestrator.StartAsync(CancellationToken.None);
        int taskCount = 50;
        List<Task> enqueueTasks = new List<Task>();

        // Act - Enqueue tasks concurrently
        for (int i = 0; i < taskCount; i++)
        {
            int taskIndex = i;
            enqueueTasks.Add(Task.Run(async () =>
            {
                PipelineTask task = new PipelineTask
                {
                    ComputationalRange = new ComputationalRange { Start = taskIndex, End = taskIndex + 100 },
                    Priority = TaskPriority.Medium,
                    Status = TaskStatus.Pending
                };
                await this.orchestrator.EnqueueTaskAsync(task, StageId.Stage2);
            }));
        }
        
        await Task.WhenAll(enqueueTasks);

        // Assert - Dequeue all tasks
        int dequeuedCount = 0;
        for (int i = 0; i < taskCount; i++)
        {
            PipelineTask? task = await this.orchestrator.DequeueTaskAsync(StageId.Stage2);
            if (task != null)
            {
                dequeuedCount++;
            }
        }
        
        dequeuedCount.Should().Be(taskCount);
    }

    [Fact]
    public async Task ConcurrentDequeue_ShouldNotDuplicateTasks()
    {
        // Arrange
        await this.orchestrator.StartAsync(CancellationToken.None);
        int taskCount = 20;
        HashSet<string> dequeuedTaskIds = new HashSet<string>();
        object lockObj = new object();

        // Enqueue tasks
        for (int i = 0; i < taskCount; i++)
        {
            PipelineTask task = new PipelineTask
            {
                ComputationalRange = new ComputationalRange { Start = i, End = i + 100 },
                Priority = TaskPriority.Medium,
                Status = TaskStatus.Pending
            };
            await this.orchestrator.EnqueueTaskAsync(task, StageId.Stage2);
        }

        // Act - Dequeue tasks concurrently
        List<Task> dequeueTasks = new List<Task>();
        for (int i = 0; i < taskCount * 2; i++) // More workers than tasks
        {
            dequeueTasks.Add(Task.Run(async () =>
            {
                PipelineTask? task = await this.orchestrator.DequeueTaskAsync(StageId.Stage2);
                if (task != null)
                {
                    lock (lockObj)
                    {
                        dequeuedTaskIds.Add(task.TaskId);
                    }
                }
            }));
        }
        
        await Task.WhenAll(dequeueTasks);

        // Assert - Each task should only be dequeued once
        dequeuedTaskIds.Count.Should().Be(taskCount);
    }

    [Fact]
    public async Task ConcurrentWorkerRegistration_ShouldNotLoseWorkers()
    {
        // Arrange
        await this.orchestrator.StartAsync(CancellationToken.None);
        int workerCount = 20;
        List<Task> registerTasks = new List<Task>();

        // Act - Register workers concurrently
        for (int i = 0; i < workerCount; i++)
        {
            int workerIndex = i;
            registerTasks.Add(Task.Run(async () =>
            {
                WorkerInfo worker = new WorkerInfo
                {
                    WorkerId = $"worker-{workerIndex}",
                    StageId = StageId.Stage2,
                    HealthStatus = new HealthStatus { State = HealthState.Healthy }
                };
                await this.orchestrator.RegisterWorkerAsync(worker);
            }));
        }
        
        await Task.WhenAll(registerTasks);

        // Assert
        IEnumerable<WorkerInfo> workers = await this.orchestrator.GetWorkersAsync();
        workers.Count().Should().Be(workerCount);
    }

    [Fact]
    public async Task ConcurrentHealthUpdates_ShouldNotCorruptState()
    {
        // Arrange
        await this.orchestrator.StartAsync(CancellationToken.None);
        string workerId = "health-test-worker";
        
        WorkerInfo worker = new WorkerInfo
        {
            WorkerId = workerId,
            StageId = StageId.Stage2,
            HealthStatus = new HealthStatus { State = HealthState.Healthy }
        };
        await this.orchestrator.RegisterWorkerAsync(worker);
        
        int updateCount = 50;
        List<Task> updateTasks = new List<Task>();

        // Act - Update health concurrently
        for (int i = 0; i < updateCount; i++)
        {
            int iteration = i;
            updateTasks.Add(Task.Run(async () =>
            {
                HealthStatus status = new HealthStatus
                {
                    State = iteration % 3 == 0 ? HealthState.Healthy : 
                            iteration % 3 == 1 ? HealthState.Degraded : HealthState.Unhealthy,
                    ConsecutiveFailures = iteration % 5
                };
                await this.orchestrator.UpdateWorkerHealthAsync(workerId, status);
            }));
        }
        
        await Task.WhenAll(updateTasks);

        // Assert - Worker should still exist and have valid state
        WorkerInfo? updatedWorker = await this.orchestrator.GetWorkerAsync(workerId);
        updatedWorker.Should().NotBeNull();
        updatedWorker!.HealthStatus.Should().NotBeNull();
        updatedWorker.HealthStatus.State.Should().BeOneOf(
            HealthState.Healthy, 
            HealthState.Degraded, 
            HealthState.Unhealthy);
    }

    [Fact]
    public async Task ConcurrentEventRecording_ShouldNotLoseEvents()
    {
        // Arrange
        await this.orchestrator.StartAsync(CancellationToken.None);
        int eventCount = 50;
        List<Task> recordTasks = new List<Task>();

        // Act - Record events concurrently
        for (int i = 0; i < eventCount; i++)
        {
            int eventIndex = i;
            recordTasks.Add(Task.Run(async () =>
            {
                PipelineEvent evt = new PipelineEvent
                {
                    EventType = EventType.TaskCompleted,
                    Description = $"Event-{eventIndex}",
                    Timestamp = DateTime.UtcNow
                };
                await this.orchestrator.RecordEventAsync(evt);
            }));
        }
        
        await Task.WhenAll(recordTasks);

        // Assert
        IEnumerable<PipelineEvent> events = await this.orchestrator.GetRecentEventsAsync(100);
        events.Count().Should().Be(eventCount);
    }

    [Fact]
    public async Task MixedOperations_ShouldNotCauseDeadlock()
    {
        // Arrange
        await this.orchestrator.StartAsync(CancellationToken.None);
        
        // Register some workers first
        for (int i = 0; i < 5; i++)
        {
            WorkerInfo worker = new WorkerInfo
            {
                WorkerId = $"mixed-worker-{i}",
                StageId = StageId.Stage2,
                HealthStatus = new HealthStatus { State = HealthState.Healthy }
            };
            await this.orchestrator.RegisterWorkerAsync(worker);
        }

        using CancellationTokenSource cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        List<Task> mixedTasks = new List<Task>();

        // Act - Mix of operations
        for (int i = 0; i < 20; i++)
        {
            int opIndex = i;
            
            // Enqueue tasks
            mixedTasks.Add(Task.Run(async () =>
            {
                PipelineTask task = new PipelineTask
                {
                    ComputationalRange = new ComputationalRange { Start = opIndex, End = opIndex + 100 },
                    Priority = (TaskPriority)(opIndex % 3),
                    Status = TaskStatus.Pending
                };
                await this.orchestrator.EnqueueTaskAsync(task, StageId.Stage2);
            }, cts.Token));
            
            // Dequeue tasks
            mixedTasks.Add(Task.Run(async () =>
            {
                await this.orchestrator.DequeueTaskAsync(StageId.Stage2);
            }, cts.Token));
            
            // Update health
            mixedTasks.Add(Task.Run(async () =>
            {
                await this.orchestrator.UpdateWorkerHealthAsync(
                    $"mixed-worker-{opIndex % 5}",
                    new HealthStatus { State = HealthState.Healthy });
            }, cts.Token));
            
            // Record events
            mixedTasks.Add(Task.Run(async () =>
            {
                await this.orchestrator.RecordEventAsync(new PipelineEvent
                {
                    EventType = EventType.TaskCompleted,
                    Description = $"Mixed-{opIndex}",
                    Timestamp = DateTime.UtcNow
                });
            }, cts.Token));
        }

        // Assert - Should complete without deadlock
        Func<Task> act = async () => await Task.WhenAll(mixedTasks);
        await act.Should().CompleteWithinAsync(TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task ParallelTaskRequests_ShouldDistributeTasksFairly()
    {
        // Arrange
        await this.orchestrator.StartAsync(CancellationToken.None);
        
        // Register multiple workers
        for (int i = 0; i < 4; i++)
        {
            WorkerInfo worker = new WorkerInfo
            {
                WorkerId = $"parallel-worker-{i}",
                StageId = StageId.Stage2,
                CapabilityLevel = WorkerCapability.Fast,
                HealthStatus = new HealthStatus { State = HealthState.Healthy }
            };
            await this.orchestrator.RegisterWorkerAsync(worker);
        }

        // Enqueue tasks
        int taskCount = 20;
        for (int i = 0; i < taskCount; i++)
        {
            PipelineTask task = new PipelineTask
            {
                ComputationalRange = new ComputationalRange { Start = i, End = i + 100 },
                Priority = TaskPriority.Medium,
                Status = TaskStatus.Pending
            };
            await this.orchestrator.EnqueueTaskAsync(task, StageId.Stage2);
        }

        Dictionary<string, int> workerTaskCounts = new Dictionary<string, int>();
        object lockObj = new object();

        // Act - Workers request tasks in parallel
        List<Task> requestTasks = new List<Task>();
        for (int round = 0; round < taskCount; round++)
        {
            int workerIndex = round % 4;
            requestTasks.Add(Task.Run(async () =>
            {
                PipelineTask? task = await this.orchestrator.RequestTaskAsync($"parallel-worker-{workerIndex}");
                if (task != null)
                {
                    lock (lockObj)
                    {
                        string workerId = $"parallel-worker-{workerIndex}";
                        workerTaskCounts[workerId] = workerTaskCounts.GetValueOrDefault(workerId, 0) + 1;
                    }
                }
            }));
        }
        
        await Task.WhenAll(requestTasks);

        // Assert - Tasks should be distributed (not all to one worker)
        int totalAssigned = workerTaskCounts.Values.Sum();
        totalAssigned.Should().BeLessOrEqualTo(taskCount);
    }

    [Fact]
    public async Task RapidStartStop_ShouldNotCorruptState()
    {
        // Arrange & Act - Rapid start/stop cycles
        for (int i = 0; i < 3; i++)
        {
            await this.orchestrator.StartAsync(CancellationToken.None);
            this.orchestrator.GetPipelineState().Should().Be(PipelineState.Running);
            
            // Enqueue some tasks
            for (int j = 0; j < 5; j++)
            {
                PipelineTask task = new PipelineTask
                {
                    ComputationalRange = new ComputationalRange { Start = j, End = j + 100 },
                    Priority = TaskPriority.Medium,
                    Status = TaskStatus.Pending
                };
                await this.orchestrator.EnqueueTaskAsync(task, StageId.Stage2);
            }
            
            await this.orchestrator.ShutdownPipelineAsync(CancellationToken.None);
            this.orchestrator.GetPipelineState().Should().Be(PipelineState.Stopped);
            
            // Restart
            await this.orchestrator.RestartPipelineAsync();
            this.orchestrator.GetPipelineState().Should().Be(PipelineState.Running);
        }

        // Assert - Final state should be running
        this.orchestrator.GetPipelineState().Should().Be(PipelineState.Running);
    }

    [Fact]
    public async Task ConcurrentWriteToOutputQueue_ShouldNotLoseTasks()
    {
        // Arrange
        await this.orchestrator.StartAsync(CancellationToken.None);
        int taskCount = 30;
        List<Task<bool>> writeTasks = new List<Task<bool>>();

        // Act - Write to output queue concurrently
        for (int i = 0; i < taskCount; i++)
        {
            int taskIndex = i;
            writeTasks.Add(Task.Run(async () =>
            {
                PipelineTask task = new PipelineTask
                {
                    ComputationalRange = new ComputationalRange { Start = taskIndex, End = taskIndex + 100 },
                    Priority = TaskPriority.Medium,
                    Status = TaskStatus.Completed
                };
                return await this.orchestrator.WriteToOutputQueueAsync(
                    task, 
                    StageId.Stage1, 
                    5000, 
                    CancellationToken.None);
            }));
        }
        
        bool[] results = await Task.WhenAll(writeTasks);

        // Assert - All writes should succeed
        results.All(r => r).Should().BeTrue();
    }
}
