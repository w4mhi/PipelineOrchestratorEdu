using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PipelineOrchestrator.Models;

namespace PipelineOrchestrator.Services;

/// <summary>
/// Service responsible for collecting, aggregating, and tracking pipeline metrics and throughput.
/// </summary>
public class MetricsCollectorService : IMetricsCollector
{
    private readonly IPipelineOrchestrator orchestrator;
    private readonly PipelineConfig config;
    private readonly ILogger<MetricsCollectorService> logger;
    private readonly Dictionary<StageId, Queue<ThroughputDataPoint>> throughputHistoryByStage = new();
    private readonly object historyLock = new();
    private PipelineState lastKnownState = PipelineState.Running;

    /// <summary>
    /// Initializes a new instance of the <see cref="MetricsCollectorService"/> class.
    /// </summary>
    /// <param name="config">The pipeline configuration.</param>
    /// <param name="orchestrator">The pipeline orchestrator service.</param>
    /// <param name="logger">The logger instance.</param>
    public MetricsCollectorService(
        IOptions<PipelineConfig> config,
        IPipelineOrchestrator orchestrator,
        ILogger<MetricsCollectorService> logger)
    {
        this.orchestrator = orchestrator;
        this.config = config.Value;
        this.logger = logger;
        
        // Initialize throughput history for all stages
        foreach (StageConfig stageConfig in this.config.Stages)
        {
            StageId stageId = (StageId)stageConfig.StageNumber;
            this.throughputHistoryByStage[stageId] = new Queue<ThroughputDataPoint>();
        }
    }

    /// <summary>
    /// Collects a comprehensive snapshot of the current pipeline state including stages, workers, and metrics.
    /// </summary>
    /// <returns>A complete pipeline state snapshot.</returns>
    public async Task<PipelineStateSnapshot> CollectCurrentStateAsync()
    {
        PipelineStateSnapshot snapshot = new PipelineStateSnapshot
        {
            Timestamp = DateTime.UtcNow,
            CurrentState = this.orchestrator.GetPipelineState(),
            Stages = new List<PipelineStageSnapshot>()
        };
        
        this.HandlePipelineStateChange(snapshot.CurrentState);
        await this.CollectStageSnapshotsAsync(snapshot);
        this.CalculateSnapshotTotals(snapshot);
        await this.CalculateBackpressureAsync(snapshot);
        this.AddThroughputHistory(snapshot);

        return snapshot;
    }

    /// <summary>
    /// Handles pipeline state changes - clears history when shutting down.
    /// </summary>
    private void HandlePipelineStateChange(PipelineState currentState)
    {
        if (currentState != this.lastKnownState)
        {
            if (currentState == PipelineState.ShuttingDown || currentState == PipelineState.Stopped)
            {
                this.ClearThroughputHistory();
            }
            this.lastKnownState = currentState;
        }
    }

    /// <summary>
    /// Collects snapshots for all configured stages.
    /// </summary>
    private async Task CollectStageSnapshotsAsync(PipelineStateSnapshot snapshot)
    {
        foreach (StageConfig stageConfig in this.config.Stages)
        {
            StageId stageId = (StageId)stageConfig.StageNumber;
            PipelineStage? stage = await this.orchestrator.GetStageAsync(stageId);
            
            if (stage == null) continue;
            
            PipelineStageSnapshot stageSnapshot = await this.CreateStageSnapshotAsync(stageConfig, stage);
            snapshot.Stages.Add(stageSnapshot);
        }
    }

    /// <summary>
    /// Creates a snapshot for a single stage.
    /// </summary>
    private async Task<PipelineStageSnapshot> CreateStageSnapshotAsync(StageConfig stageConfig, PipelineStage stage)
    {
        StageId stageId = (StageId)stageConfig.StageNumber;
        
        int inputCapacity = stageConfig.StageNumber == 1 
            ? 0 
            : this.config.GetStage(stageConfig.StageNumber - 1)?.OutputQueueCapacity ?? 0;
        
        int outputCapacity = stageConfig.StageNumber == this.config.Stages.Count 
            ? 0 
            : stageConfig.OutputQueueCapacity;
        
        PipelineStageSnapshot stageSnapshot = new PipelineStageSnapshot
        {
            StageId = stageId,
            Name = stage.Name,
            WorkerCount = stage.WorkerCount,
            HealthyWorkerCount = stage.HealthyWorkerCount,
            InputQueueDepth = stage.InputQueueDepth,
            OutputQueueDepth = stage.OutputQueueDepth,
            InputQueueCapacity = inputCapacity,
            OutputQueueCapacity = outputCapacity,
            ThroughputPerMinute = await this.CalculateThroughputAsync(stageId),
            Workers = this.CreateWorkerSnapshots(stage)
        };
        
        stageSnapshot.InputBackpressurePercentage = stageSnapshot.InputQueueCapacity > 0
            ? (stageSnapshot.InputQueueDepth * 100.0 / stageSnapshot.InputQueueCapacity)
            : 0;
        stageSnapshot.OutputBackpressurePercentage = stageSnapshot.OutputQueueCapacity > 0
            ? (stageSnapshot.OutputQueueDepth * 100.0 / stageSnapshot.OutputQueueCapacity)
            : 0;
        
        return stageSnapshot;
    }

    /// <summary>
    /// Creates worker snapshots for a stage.
    /// </summary>
    private List<WorkerSnapshot> CreateWorkerSnapshots(PipelineStage stage)
    {
        return stage.Workers.Select(w => new WorkerSnapshot
        {
            WorkerId = w.WorkerId,
            HealthState = w.HealthStatus.State,
            IsIdle = w.IsIdle,
            CurrentTaskId = w.CurrentTask?.TaskId,
            CurrentTaskPriority = w.CurrentTask?.Priority,
            CurrentTaskElapsedMs = w.CurrentTask != null && w.CurrentTask.AssignedAt.HasValue
                ? (DateTime.UtcNow - w.CurrentTask.AssignedAt.Value).TotalMilliseconds
                : null,
            TasksCompleted = w.TasksCompletedCount,
            ErrorRate = w.ErrorRate,
            AverageProcessingTimeMs = w.AverageProcessingTimeMs
        }).ToList();
    }

    /// <summary>
    /// Calculates totals and identifies bottleneck.
    /// </summary>
    private void CalculateSnapshotTotals(PipelineStateSnapshot snapshot)
    {
        snapshot.TotalHealthyWorkers = snapshot.Stages.Sum(s => s.HealthyWorkerCount);
        snapshot.TotalUnhealthyWorkers = snapshot.Stages.Sum(s => 
            s.Workers.Count(w => w.HealthState == HealthState.Unhealthy));

        int maxQueueDepth = snapshot.Stages.Max(s => s.InputQueueDepth);
        if (maxQueueDepth > 0)
        {
            snapshot.BottleneckStageId = snapshot.Stages
                .FirstOrDefault(s => s.InputQueueDepth == maxQueueDepth)?.StageId;
        }

        snapshot.TotalThroughputPerMinute = snapshot.Stages.Sum(s => s.ThroughputPerMinute);
    }

    /// <summary>
    /// Calculates backpressure metrics.
    /// </summary>
    private async Task CalculateBackpressureAsync(PipelineStateSnapshot snapshot)
    {
        int stage2QueueDepth = await this.orchestrator.GetStage2QueueDepthAsync();
        int stage2Capacity = this.config.GetStage(1)?.OutputQueueCapacity ?? 20;
        snapshot.BackpressurePercentage = stage2Capacity > 0 ? (stage2QueueDepth * 100.0 / stage2Capacity) : 0;
        snapshot.BackpressureActive = stage2QueueDepth > this.config.Queue.BackpressureThreshold;
    }

    /// <summary>
    /// Adds aggregated throughput history to the snapshot.
    /// </summary>
    private void AddThroughputHistory(PipelineStateSnapshot snapshot)
    {
        lock (this.historyLock)
        {
            List<ThroughputDataPoint> allDataPoints = new List<ThroughputDataPoint>();
            foreach (Queue<ThroughputDataPoint> queue in this.throughputHistoryByStage.Values)
            {
                allDataPoints.AddRange(queue);
            }
            snapshot.ThroughputHistory = allDataPoints.OrderBy(dp => dp.Timestamp).ToList();
        }
    }

    public async Task<double> CalculateThroughputAsync(StageId stageId)
    {
        PipelineStage? stage = await this.orchestrator.GetStageAsync(stageId);
        if (stage == null) return 0.0;

        // If pipeline is not running, return 0 throughput
        PipelineState currentState = this.orchestrator.GetPipelineState();
        if (currentState != PipelineState.Running)
        {
            return 0.0;
        }

        // Calculate throughput based on the throughput history window for this specific stage
        lock (this.historyLock)
        {
            if (!this.throughputHistoryByStage.ContainsKey(stageId))
            {
                this.logger.LogDebug("Stage {StageId} has no throughput history yet", stageId);
                return 0.0;
            }
            
            DateTime cutoff = DateTime.UtcNow.AddSeconds(-this.config.Monitoring.ThroughputHistorySeconds);
            List<ThroughputDataPoint> dataPoints = this.throughputHistoryByStage[stageId].ToList();
            int recentCompletions = dataPoints
                .Where(dp => dp.Timestamp >= cutoff)
                .Sum(dp => dp.TasksCompleted);
            
            this.logger.LogDebug(
                "Stage {StageId} throughput calc: {DataPoints} data points, " +
                "{Recent} recent completions in last {Window}s",
                stageId,
                dataPoints.Count,
                recentCompletions,
                this.config.Monitoring.ThroughputHistorySeconds);
            
            if (recentCompletions > 0)
            {
                double elapsedMinutes = this.config.Monitoring.ThroughputHistorySeconds / 60.0;
                double throughput = recentCompletions / elapsedMinutes;
                this.logger.LogDebug("Stage {StageId} throughput: {Throughput} tasks/min", stageId, throughput);
                return throughput;
            }
        }
        
        return 0.0;
    }

    public async Task<Dictionary<StageId, int>> GetQueueDepthsAsync()
    {
        Dictionary<StageId, int> depths = new Dictionary<StageId, int>();
        foreach (StageId stageId in Enum.GetValues<StageId>())
        {
            PipelineStage? stage = await this.orchestrator.GetStageAsync(stageId);
            depths[stageId] = stage!.InputQueueDepth;
        }
        return depths;
    }

    public void RecordThroughput(int tasksCompleted)
    {
        // Legacy method - not used anymore
        this.logger.LogWarning("RecordThroughput(int) called without stageId - ignoring");
    }
    
    public void RecordThroughput(StageId stageId, int tasksCompleted)
    {
        lock (this.historyLock)
        {
            if (!this.throughputHistoryByStage.ContainsKey(stageId))
            {
                this.throughputHistoryByStage[stageId] = new Queue<ThroughputDataPoint>();
            }
            
            DateTime now = DateTime.UtcNow;
            Queue<ThroughputDataPoint> queue = this.throughputHistoryByStage[stageId];
            
            // Aggregate completions within the same second
            if (queue.Count > 0)
            {
                ThroughputDataPoint last = queue.Last();
                if ((now - last.Timestamp).TotalSeconds < 1)
                {
                    // Update existing data point
                    last.TasksCompleted += tasksCompleted;
                    this.logger.LogDebug(
                        "Stage {StageId} throughput updated: {Count} tasks",
                        stageId,
                        last.TasksCompleted);
                    return;
                }
            }
            
            // Create new data point
            queue.Enqueue(new ThroughputDataPoint
            {
                Timestamp = now,
                TasksCompleted = tasksCompleted
            });
            
            this.logger.LogDebug(
                "Stage {StageId} new throughput data point: {Count} tasks at {Time}",
                stageId,
                tasksCompleted,
                now);

            // Clean up old data points beyond the history window
            DateTime cutoff = now.AddSeconds(-this.config.Monitoring.ThroughputHistorySeconds);
            while (queue.Count > 0 && queue.Peek().Timestamp < cutoff)
            {
                queue.Dequeue();
            }
            
            // Also limit by max data points
            while (queue.Count > this.config.Monitoring.MaxThroughputDataPoints)
            {
                queue.Dequeue();
            }
        }
    }

    public void RecordThroughput(double throughput)
    {
        // Legacy method - not used anymore
        this.logger.LogWarning("RecordThroughput(double) called without stageId - ignoring");
    }

    public Task<Dictionary<TaskPriority, double>> GetAverageCompletionTimeByPriorityAsync()
    {
        // Placeholder - would track completion times by priority
        Dictionary<TaskPriority, double> result = new Dictionary<TaskPriority, double>();
        return Task.FromResult(result);
    }

    public Task<StageId?> IdentifyBottleneckAsync()
    {
        // Identifies the stage with highest input queue depth
        // This is calculated in CollectCurrentStateAsync
        return Task.FromResult<StageId?>(null);
    }

    public void RecordTaskCompletion(string taskId, TaskPriority priority, double durationMs)
    {
        // Placeholder for tracking task completion metrics
        this.logger.LogDebug("Task {TaskId} completed with priority {Priority} in {Duration}ms",
            taskId, priority, durationMs);
    }
    
    public void ClearThroughputHistory()
    {
        lock (this.historyLock)
        {
            foreach (Queue<ThroughputDataPoint> queue in this.throughputHistoryByStage.Values)
            {
                queue.Clear();
            }
            this.logger.LogInformation("Throughput history cleared for all stages");
        }
    }
}
