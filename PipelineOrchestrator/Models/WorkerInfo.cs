using System;

namespace PipelineOrchestrator.Models;

/// <summary>
/// Represents comprehensive information about a worker in the pipeline.
/// </summary>
public class WorkerInfo
{
    /// <summary>
    /// Gets or sets the unique identifier for this worker.
    /// </summary>
    public string WorkerId { get; set; } = string.Empty;
    
    /// <summary>
    /// Gets or sets the stage this worker belongs to.
    /// </summary>
    public StageId StageId { get; set; }
    
    /// <summary>
    /// Gets or sets the processing capability level of this worker.
    /// </summary>
    public WorkerCapability CapabilityLevel { get; set; }
    
    /// <summary>
    /// Gets or sets the health status tracking for this worker.
    /// </summary>
    public HealthStatus HealthStatus { get; set; } = new();
    
    /// <summary>
    /// Gets or sets the task currently being processed by this worker.
    /// </summary>
    public PipelineTask? CurrentTask { get; set; }
    
    /// <summary>
    /// Gets or sets the total number of tasks successfully completed by this worker.
    /// </summary>
    public int TasksCompletedCount { get; set; }
    
    /// <summary>
    /// Gets or sets the total number of errors encountered by this worker.
    /// </summary>
    public int TotalErrorCount { get; set; }
    
    /// <summary>
    /// Gets or sets the average processing time in milliseconds for this worker.
    /// </summary>
    public double AverageProcessingTimeMs { get; set; }
    
    /// <summary>
    /// Gets or sets the timestamp of the last heartbeat received from this worker.
    /// </summary>
    public DateTime LastHeartbeatAt { get; set; } = DateTime.UtcNow;
    
    /// <summary>
    /// Gets or sets the timestamp when this worker was registered with the pipeline.
    /// </summary>
    public DateTime RegisteredAt { get; set; } = DateTime.UtcNow;
    
    /// <summary>
    /// Gets a value indicating whether this worker is currently idle (not processing a task).
    /// </summary>
    public bool IsIdle => CurrentTask == null;
    
    /// <summary>
    /// Gets a value indicating whether this worker is currently busy (processing a task).
    /// </summary>
    public bool IsBusy => CurrentTask != null;
    
    /// <summary>
    /// Gets the error rate as a ratio of errors to total operations.
    /// </summary>
    public double ErrorRate => TotalErrorCount / Math.Max(1.0, TasksCompletedCount + TotalErrorCount);
}
