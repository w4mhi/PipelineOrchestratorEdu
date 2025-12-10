using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PipelineOrchestrator.Models;

namespace PipelineOrchestrator.Services;

/// <summary>
/// Core orchestration service that manages the pipeline, workers, task queues,
/// and inter-stage communication.
/// </summary>
public class PipelineOrchestratorService : IPipelineOrchestrator, IHostedService
{
    private readonly ConcurrentDictionary<string, WorkerInfo> workers = new();
    private readonly ConcurrentDictionary<StageId, Channel<PipelineTask>> inputQueues = new();
    private readonly ConcurrentDictionary<StageId, Channel<PipelineTask>> outputQueues = new();
    private readonly ConcurrentDictionary<StageId, int> inputQueueDepths = new();
    private readonly ConcurrentDictionary<StageId, int> outputQueueDepths = new();
    private readonly ConcurrentQueue<PipelineTask> deadLetterQueue = new();
    private readonly ConcurrentQueue<PipelineEvent> recentEvents = new();
    private readonly PipelineConfig config;
    private readonly ILogger<PipelineOrchestratorService> logger;
    private CancellationTokenSource cancellationTokenSource = new();
    private readonly List<Task> connectionTasks = new();
    private PipelineState currentState = PipelineState.Running;

    /// <summary>
    /// Initializes a new instance of the <see cref="PipelineOrchestratorService"/> class.
    /// </summary>
    /// <param name="config">The pipeline configuration.</param>
    /// <param name="logger">The logger instance.</param>
    public PipelineOrchestratorService(
        IOptions<PipelineConfig> config,
        ILogger<PipelineOrchestratorService> logger)
    {
        this.config = config.Value;
        this.logger = logger;
        this.cancellationTokenSource = new CancellationTokenSource();
        this.InitializeQueues();
    }

    /// <summary>
    /// Initializes the input and output queues for all pipeline stages dynamically.
    /// </summary>
    private void InitializeQueues()
    {
        for (int i = 0; i < this.config.Stages.Count; i++)
        {
            StageConfig stageConfig = this.config.Stages[i];
            StageId stageId = (StageId)stageConfig.StageNumber;
            
            this.InitializeInputQueue(stageConfig, stageId, i);
            this.InitializeOutputQueue(stageConfig, stageId, i);
            
            // Initialize queue depth counters
            this.inputQueueDepths[stageId] = 0;
            this.outputQueueDepths[stageId] = 0;
        }
    }

    /// <summary>
    /// Initializes the input queue for a stage.
    /// </summary>
    private void InitializeInputQueue(StageConfig stageConfig, StageId stageId, int stageIndex)
    {
        // Stage 1 has unbounded input (generates tasks), all others have bounded input
        if (stageConfig.StageNumber == 1)
        {
            this.inputQueues[stageId] = Channel.CreateUnbounded<PipelineTask>();
        }
        else
        {
            // Input capacity is the previous stage's output capacity
            StageConfig prevStage = this.config.Stages[stageIndex - 1];
            BoundedChannelOptions inputOptions = new BoundedChannelOptions(prevStage.OutputQueueCapacity)
            {
                FullMode = BoundedChannelFullMode.Wait
            };
            this.inputQueues[stageId] = Channel.CreateBounded<PipelineTask>(inputOptions);
        }
    }

    /// <summary>
    /// Initializes the output queue for a stage.
    /// </summary>
    private void InitializeOutputQueue(StageConfig stageConfig, StageId stageId, int stageIndex)
    {
        // Last stage has unbounded output, all others have bounded output
        if (stageIndex == this.config.Stages.Count - 1)
        {
            this.outputQueues[stageId] = Channel.CreateUnbounded<PipelineTask>();
        }
        else
        {
            BoundedChannelOptions outputOptions = new BoundedChannelOptions(stageConfig.OutputQueueCapacity)
            {
                FullMode = BoundedChannelFullMode.Wait
            };
            this.outputQueues[stageId] = Channel.CreateBounded<PipelineTask>(outputOptions);
        }
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        this.logger.LogInformation(
            "Starting Pipeline Orchestrator Service with {StageCount} stages",
            this.config.Stages.Count);
        
        // Clear previous connection tasks
        this.connectionTasks.Clear();
        
        // Connect all stages dynamically: Stage[i].Output -> Stage[i+1].Input
        for (int i = 0; i < this.config.Stages.Count - 1; i++)
        {
            StageId sourceStage = (StageId)this.config.Stages[i].StageNumber;
            StageId targetStage = (StageId)this.config.Stages[i + 1].StageNumber;
            
            Task connectionTask = Task.Run(
                () => this.ConnectStagesAsync(
                    sourceStage,
                    targetStage,
                    this.cancellationTokenSource.Token),
                cancellationToken);
            this.connectionTasks.Add(connectionTask);
        }
        
        return Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        this.logger.LogInformation("Stopping Pipeline Orchestrator Service");
        
        // First, do graceful shutdown to drain queues
        await this.ShutdownPipelineAsync(cancellationToken);
        
        try
        {
            this.cancellationTokenSource.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // Already disposed
        }
        
        // Wait for all connection tasks to complete with timeout
        if (this.connectionTasks.Count > 0)
        {
            try
            {
                using CancellationTokenSource timeoutCts = new CancellationTokenSource(
                    TimeSpan.FromSeconds(this.config.General.ConnectionTaskTimeoutSeconds));
                await Task.WhenAll(this.connectionTasks).WaitAsync(timeoutCts.Token);
            }
            catch (OperationCanceledException)
            {
                this.logger.LogWarning("Connection tasks did not complete within timeout");
            }
            catch (Exception ex)
            {
                this.logger.LogError(ex, "Error stopping connection tasks");
            }
        }
        
        try
        {
            this.cancellationTokenSource.Dispose();
        }
        catch (ObjectDisposedException)
        {
            // Already disposed
        }
    }
    
    public PipelineState GetPipelineState()
    {
        return this.currentState;
    }
    
    public async Task ShutdownPipelineAsync(CancellationToken cancellationToken = default)
    {
        this.logger.LogInformation("Initiating graceful pipeline shutdown");
        this.currentState = PipelineState.ShuttingDown;
        
        await this.WaitForQueuesToDrainAsync(cancellationToken);
        await this.CancelWorkersAndCloseChannelsAsync();
        this.ResetWorkerHealthStates();
        
        this.currentState = PipelineState.Stopped;
        this.logger.LogInformation("Pipeline shutdown complete - all stages stopped gracefully");
        
        // Give time for the final state to be broadcast (allow 2-3 broadcast cycles)
        await Task.Delay(this.config.General.ErrorDelayMs * 5, cancellationToken);
    }

    /// <summary>
    /// Waits for all queues to drain naturally during shutdown.
    /// </summary>
    private async Task WaitForQueuesToDrainAsync(CancellationToken cancellationToken)
    {
        this.logger.LogInformation("Waiting for all queues to drain naturally...");
        int maxWaitSeconds = this.config.General.ShutdownDrainMaxWaitSeconds;
        int pollIntervalMs = this.config.General.ShutdownDrainPollIntervalMs;
        int waitedMs = 0;
        bool allEmpty = false;
        
        while (waitedMs < maxWaitSeconds * 1000 && !allEmpty && !cancellationToken.IsCancellationRequested)
        {
            await Task.Delay(pollIntervalMs, cancellationToken);
            waitedMs += pollIntervalMs;
            allEmpty = this.CheckAllQueuesEmpty();
            
            if (allEmpty)
            {
                this.logger.LogInformation("All queues empty after {Seconds} seconds", waitedMs / 1000);
            }
        }
        
        if (!allEmpty)
        {
            this.logger.LogWarning(
                "Timeout waiting for queues to drain after {Seconds} seconds - proceeding with shutdown",
                maxWaitSeconds);
        }
    }

    /// <summary>
    /// Checks if all queues are empty and syncs tracked depths with actual counts.
    /// </summary>
    private bool CheckAllQueuesEmpty()
    {
        bool allEmpty = true;
        
        foreach (StageConfig stageConfig in this.config.Stages)
        {
            StageId stageId = (StageId)stageConfig.StageNumber;
            
            int actualInputCount = this.inputQueues[stageId].Reader.Count;
            int actualOutputCount = this.outputQueues[stageId].Reader.Count;
            
            this.inputQueueDepths[stageId] = actualInputCount;
            this.outputQueueDepths[stageId] = actualOutputCount;
            
            if (actualInputCount > 0)
            {
                allEmpty = false;
                this.logger.LogDebug("Stage {StageNumber} still has tasks: input={Input}", 
                    stageConfig.StageNumber, actualInputCount);
            }
            
            bool isLastStage = stageConfig.StageNumber == this.config.Stages.Count;
            if (!isLastStage && actualOutputCount > 0)
            {
                allEmpty = false;
                this.logger.LogDebug("Stage {StageNumber} still has tasks: output={Output}", 
                    stageConfig.StageNumber, actualOutputCount);
            }
        }
        
        return allEmpty;
    }

    /// <summary>
    /// Cancels workers and closes all channels during shutdown.
    /// </summary>
    private async Task CancelWorkersAndCloseChannelsAsync()
    {
        this.logger.LogInformation("Cancelling all worker operations");
        try
        {
            this.cancellationTokenSource.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // Already disposed
        }
        
        this.logger.LogInformation("Closing all channels");
        foreach (Channel<PipelineTask> channel in this.outputQueues.Values)
        {
            try { channel.Writer.Complete(); } catch { }
        }
        foreach (Channel<PipelineTask> channel in this.inputQueues.Values)
        {
            try { channel.Writer.Complete(); } catch { }
        }
        
        if (this.connectionTasks.Count > 0)
        {
            this.logger.LogInformation("Waiting for connection tasks to complete...");
            try
            {
                await Task.WhenAll(this.connectionTasks).WaitAsync(
                    TimeSpan.FromSeconds(this.config.General.ConnectionTaskTimeoutSeconds));
            }
            catch (Exception ex)
            {
                this.logger.LogDebug(ex, "Connection tasks completed with exceptions");
            }
        }
    }

    /// <summary>
    /// Resets all worker health states to Healthy after shutdown.
    /// </summary>
    private void ResetWorkerHealthStates()
    {
        this.logger.LogInformation("Resetting all worker health states to Healthy");
        foreach (WorkerInfo worker in this.workers.Values)
        {
            worker.HealthStatus.State = HealthState.Healthy;
            worker.HealthStatus.CircuitBreakerState = CircuitBreakerState.Closed;
            worker.HealthStatus.ConsecutiveFailures = 0;
            worker.HealthStatus.LastTransitionAt = DateTime.UtcNow;
            worker.LastHeartbeatAt = DateTime.UtcNow;
        }
    }
    
    public async Task RestartPipelineAsync()
    {
        if (this.currentState != PipelineState.Stopped)
        {
            this.logger.LogWarning("Cannot restart pipeline - current state: {State}", this.currentState);
            return;
        }
        
        this.logger.LogInformation("Restarting pipeline - workers remain registered and will resume work");
        
        // Dispose old cancellation token source
        try
        {
            this.cancellationTokenSource.Dispose();
        }
        catch (ObjectDisposedException)
        {
            // Already disposed
        }
        
        // Create new cancellation token source
        this.cancellationTokenSource = new CancellationTokenSource();
        
        // Reinitialize queues
        this.InitializeQueues();
        
        // Clear old connection tasks and restart them
        this.connectionTasks.Clear();
        for (int i = 0; i < this.config.Stages.Count - 1; i++)
        {
            StageId sourceStage = (StageId)this.config.Stages[i].StageNumber;
            StageId targetStage = (StageId)this.config.Stages[i + 1].StageNumber;
            
            Task connectionTask = Task.Run(
                () => this.ConnectStagesAsync(
                    sourceStage,
                    targetStage,
                    this.cancellationTokenSource.Token));
            this.connectionTasks.Add(connectionTask);
        }
        
        this.currentState = PipelineState.Running;
        this.logger.LogInformation("Pipeline restarted successfully - workers will re-register");
        
        await Task.CompletedTask;
    }

    private async Task ConnectStagesAsync(
        StageId sourceStage,
        StageId targetStage,
        CancellationToken cancellationToken)
    {
        Channel<PipelineTask> outputChannel = this.outputQueues[sourceStage];
        Channel<PipelineTask> inputChannel = this.inputQueues[targetStage];

        this.logger.LogInformation(
            "Connecting {SourceStage} output to {TargetStage} input",
            sourceStage,
            targetStage);

        try
        {
            await this.TransferTasksBetweenStagesAsync(
                outputChannel,
                inputChannel,
                sourceStage,
                targetStage,
                cancellationToken);
        }
        catch (ChannelClosedException)
        {
            this.logger.LogInformation(
                "Channel closed for connection between {SourceStage} and {TargetStage}",
                sourceStage,
                targetStage);
        }
        catch (OperationCanceledException)
        {
            this.logger.LogInformation(
                "Connection between {SourceStage} and {TargetStage} cancelled",
                sourceStage,
                targetStage);
        }
        catch (Exception ex)
        {
            this.logger.LogError(ex, "Error connecting {SourceStage} to {TargetStage}", sourceStage, targetStage);
        }
        finally
        {
            this.logger.LogInformation(
                "Connection between {SourceStage} and {TargetStage} stopped",
                sourceStage,
                targetStage);
        }
    }

    /// <summary>
    /// Transfers tasks from source output channel to target input channel.
    /// </summary>
    private async Task TransferTasksBetweenStagesAsync(
        Channel<PipelineTask> outputChannel,
        Channel<PipelineTask> inputChannel,
        StageId sourceStage,
        StageId targetStage,
        CancellationToken cancellationToken)
    {
        await foreach (PipelineTask task in outputChannel.Reader.ReadAllAsync(cancellationToken).ConfigureAwait(false))
        {
            if (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            
            if (this.config.Queue.InterStageTransferDelayMs > 0)
            {
                await Task.Delay(this.config.Queue.InterStageTransferDelayMs, cancellationToken).ConfigureAwait(false);
            }
            
            this.outputQueueDepths.AddOrUpdate(sourceStage, 0, (_, count) => Math.Max(0, count - 1));
            await inputChannel.Writer.WriteAsync(task, cancellationToken).ConfigureAwait(false);
            this.inputQueueDepths.AddOrUpdate(targetStage, 1, (_, count) => count + 1);
        }
    }

    public Task RegisterWorkerAsync(WorkerInfo worker)
    {
        this.workers[worker.WorkerId] = worker;
        this.logger.LogInformation("Worker registered: {WorkerId} in {Stage} with capability {Capability}",
            worker.WorkerId, worker.StageId, worker.CapabilityLevel);
        return Task.CompletedTask;
    }

    public Task DeregisterWorkerAsync(string workerId)
    {
        this.workers.TryRemove(workerId, out WorkerInfo? removed);
        this.logger.LogInformation("Worker deregistered: {WorkerId}", workerId);
        return Task.CompletedTask;
    }

    public Task<WorkerInfo?> GetWorkerAsync(string workerId)
    {
        this.workers.TryGetValue(workerId, out WorkerInfo? worker);
        return Task.FromResult(worker);
    }

    public Task<IEnumerable<WorkerInfo>> GetWorkersByStageAsync(StageId stageId)
    {
        IEnumerable<WorkerInfo> workersFiltered = this.workers.Values.Where(w => w.StageId == stageId);
        return Task.FromResult(workersFiltered);
    }

    public Task<IEnumerable<WorkerInfo>> GetWorkersAsync()
    {
        return Task.FromResult<IEnumerable<WorkerInfo>>(this.workers.Values);
    }

    public Task<int> GetStage2QueueDepthAsync()
    {
        int count = this.inputQueueDepths.GetValueOrDefault(StageId.Stage2, 0);
        return Task.FromResult(count);
    }

    public async Task EnqueueTaskAsync(PipelineTask task, StageId targetStage)
    {
        try
        {
            Channel<PipelineTask> channel = this.inputQueues[targetStage];
            await channel.Writer.WriteAsync(task);
            this.inputQueueDepths.AddOrUpdate(targetStage, 1, (_, count) => count + 1);
            this.logger.LogDebug("Task {TaskId} enqueued to {Stage}", task.TaskId, targetStage);
        }
        catch (Exception ex)
        {
            this.logger.LogError(ex, "Failed to enqueue task {TaskId} to {Stage}", task.TaskId, targetStage);
        }
    }

    public async Task<PipelineTask?> DequeueTaskAsync(StageId stage)
    {
        try
        {
            return await this.TryDequeueFromChannelAsync(stage);
        }
        catch (ChannelClosedException)
        {
            return this.HandleChannelClosedException(stage);
        }
        catch (OperationCanceledException)
        {
            this.logger.LogDebug("Dequeue operation cancelled for {Stage}", stage);
            return null;
        }
        catch (Exception ex)
        {
            this.logger.LogError(ex, "Failed to dequeue task from {Stage}", stage);
            return null;
        }
    }

    private async Task<PipelineTask?> TryDequeueFromChannelAsync(StageId stage)
    {
        Channel<PipelineTask> channel = this.inputQueues[stage];
        if (channel.Reader.TryRead(out PipelineTask? task))
        {
            this.inputQueueDepths.AddOrUpdate(stage, 0, (_, count) => Math.Max(0, count - 1));
            this.logger.LogDebug("Task {TaskId} dequeued from {Stage}", task.TaskId, stage);
            return task;
        }

        using CancellationTokenSource timeoutCts = new CancellationTokenSource(
            TimeSpan.FromSeconds(this.config.General.DequeueTimeoutSeconds));
        try
        {
            PipelineTask result = await channel.Reader.ReadAsync(timeoutCts.Token);
            this.inputQueueDepths.AddOrUpdate(stage, 0, (_, count) => Math.Max(0, count - 1));
            return result;
        }
        catch (OperationCanceledException) when (timeoutCts.IsCancellationRequested)
        {
            return null;
        }
    }

    private PipelineTask? HandleChannelClosedException(StageId stage)
    {
        if (this.currentState != PipelineState.ShuttingDown && 
            this.currentState != PipelineState.Stopped)
        {
            this.logger.LogWarning(
                "Channel for {Stage} is closed unexpectedly (state: {State})",
                stage,
                this.currentState);
        }
        return null;
    }

    public Task UpdateWorkerHealthAsync(string workerId, HealthStatus healthStatus)
    {
        if (this.workers.TryGetValue(workerId, out WorkerInfo? worker))
        {
            worker.HealthStatus = healthStatus;
            worker.LastHeartbeatAt = DateTime.UtcNow;
            this.logger.LogDebug("Worker {WorkerId} health updated: {State}", workerId, healthStatus.State);
        }
        return Task.CompletedTask;
    }

    public Task RecordEventAsync(PipelineEvent evt)
    {
        this.recentEvents.Enqueue(evt);
        while (this.recentEvents.Count > this.config.Monitoring.MaxRecentEvents)
        {
            this.recentEvents.TryDequeue(out PipelineEvent? removed);
        }
        return Task.CompletedTask;
    }

    public Task<IEnumerable<PipelineEvent>> GetRecentEventsAsync(int count)
    {
        IEnumerable<PipelineEvent> events = this.recentEvents.ToList().TakeLast(count);
        return Task.FromResult<IEnumerable<PipelineEvent>>(events);
    }

    public Task<PipelineStage?> GetStageAsync(StageId stageId)
    {
        List<WorkerInfo> workersForStage = this.workers.Values.Where(w => w.StageId == stageId).ToList();
        
        // Get the stage name from configuration based on stage number
        int stageNumber = (int)stageId;
        StageConfig? stageConfig = this.config.GetStage(stageNumber);
        string stageName = stageConfig?.StageName ?? stageId.ToString();
        
        // Format: "Stage1: One" or "Stage2: Two"
        string stageDisplayName = $"Stage{stageNumber}: {stageName}";
        
        PipelineStage stage = new PipelineStage
        {
            StageId = stageId,
            Name = stageDisplayName,
            WorkerCount = workersForStage.Count,
            InputQueueDepth = this.inputQueueDepths.GetValueOrDefault(stageId, 0),
            OutputQueueDepth = this.outputQueueDepths.GetValueOrDefault(stageId, 0),
            Workers = workersForStage
        };
        return Task.FromResult<PipelineStage?>(stage);
    }

    public Task AddToDeadLetterQueueAsync(PipelineTask task)
    {
        this.deadLetterQueue.Enqueue(task);
        this.logger.LogWarning("Task {TaskId} moved to dead letter queue after {RetryCount} failures",
            task.TaskId, task.RetryCount);
        return Task.CompletedTask;
    }

    public Channel<PipelineTask> GetOutputQueue(StageId stage) => this.outputQueues[stage];
    
    /// <summary>
    /// Writes a task to the output queue of a stage and increments the output queue depth counter.
    /// For bounded queues, this will block if the queue is full.
    /// </summary>
    public async Task<bool> WriteToOutputQueueAsync(
        PipelineTask task,
        StageId stage,
        int timeoutMs,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using CancellationTokenSource timeoutCts = 
                CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(timeoutMs);
            
            await this.outputQueues[stage].Writer.WriteAsync(task, timeoutCts.Token);
            this.outputQueueDepths.AddOrUpdate(stage, 1, (_, count) => count + 1);
            return true;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // Timeout occurred (queue full), not application shutdown
            this.logger.LogWarning(
                "Timeout writing to {Stage} output queue - queue is full (capacity reached)",
                stage);
            return false;
        }
        catch (OperationCanceledException)
        {
            // Application shutdown
            return false;
        }
    }
    
    /// <summary>
    /// Writes a task to the output queue (legacy method without timeout).
    /// </summary>
    public async Task WriteToOutputQueueAsync(
        PipelineTask task,
        StageId stage,
        CancellationToken cancellationToken = default)
    {
        await this.outputQueues[stage].Writer.WriteAsync(task, cancellationToken);
        this.outputQueueDepths.AddOrUpdate(stage, 1, (_, count) => count + 1);
    }
    
    /// <summary>
    /// Intelligently assigns a task to a worker based on health status, current load, and task priority.
    /// High priority tasks are assigned to the fastest available healthy workers.
    /// </summary>
    public async Task<PipelineTask?> RequestTaskAsync(string workerId)
    {
        if (!this.workers.TryGetValue(workerId, out WorkerInfo? worker))
        {
            this.logger.LogWarning("Unknown worker {WorkerId} requesting task", workerId);
            return null;
        }
        
        // Only Stage 2 processors use intelligent scheduling
        if (worker.StageId != StageId.Stage2)
        {
            return await this.DequeueTaskAsync(worker.StageId);
        }
        
        // Check if worker is healthy enough to receive tasks
        if (worker.HealthStatus.State == HealthState.Unhealthy)
        {
            this.logger.LogDebug("Unhealthy worker {WorkerId} cannot receive tasks", workerId);
            return null;
        }
        
        // Try to get a task from the queue
        PipelineTask? task = await this.DequeueTaskAsync(StageId.Stage2);
        if (task == null)
        {
            return null;
        }
        
        // For high priority tasks, check if this is the best worker available
        if (task.Priority == TaskPriority.High)
        {
            // Find the fastest healthy idle worker
            WorkerInfo? bestWorker = this.workers.Values
                .Where(w => w.StageId == StageId.Stage2 
                    && w.HealthStatus.State == HealthState.Healthy 
                    && w.IsIdle)
                .OrderBy(w => w.CapabilityLevel) // Fast < Medium < Slow
                .FirstOrDefault();
            
            // If current worker is not the best available, re-queue and return null
            if (bestWorker != null && bestWorker.WorkerId != workerId)
            {
                // Re-queue at the front for another worker to pick up
                await this.EnqueueTaskAsync(task, StageId.Stage2);
                this.logger.LogDebug(
                    "High priority task {TaskId} held for faster worker {BestWorkerId} " +
                    "instead of {WorkerId}",
                    task.TaskId,
                    bestWorker.WorkerId,
                    workerId);
                return null;
            }
        }
        
        this.logger.LogDebug(
            "Assigned task {TaskId} (Priority: {Priority}) to worker {WorkerId} " +
            "(Capability: {Capability})",
            task.TaskId,
            task.Priority,
            workerId,
            worker.CapabilityLevel);
        
        return task;
    }
    
    /// <summary>
    /// Updates the busy status of a worker.
    /// </summary>
    public Task UpdateWorkerBusyStatusAsync(string workerId, bool isBusy)
    {
        if (this.workers.TryGetValue(workerId, out WorkerInfo? worker))
        {
            if (!isBusy)
            {
                worker.CurrentTask = null;
            }
            this.logger.LogTrace("Worker {WorkerId} busy status updated: {IsBusy}", workerId, isBusy);
        }
        return Task.CompletedTask;
    }
}
