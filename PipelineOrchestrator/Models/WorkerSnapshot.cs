namespace PipelineOrchestrator.Models;

/// <summary>
/// Represents a point-in-time snapshot of a worker's state for monitoring and display purposes.
/// </summary>
public class WorkerSnapshot
{
    /// <summary>
    /// Gets or sets the unique identifier for this worker.
    /// </summary>
    public string WorkerId { get; set; } = string.Empty;
    
    /// <summary>
    /// Gets or sets the current health state of the worker.
    /// </summary>
    public HealthState HealthState { get; set; }
    
    /// <summary>
    /// Gets or sets a value indicating whether the worker is currently idle.
    /// </summary>
    public bool IsIdle { get; set; }
    
    /// <summary>
    /// Gets or sets the ID of the task currently being processed, if any.
    /// </summary>
    public string? CurrentTaskId { get; set; }
    
    /// <summary>
    /// Gets or sets the priority of the task currently being processed, if any.
    /// </summary>
    public TaskPriority? CurrentTaskPriority { get; set; }
    
    /// <summary>
    /// Gets or sets the elapsed time in milliseconds for the current task, if any.
    /// </summary>
    public double? CurrentTaskElapsedMs { get; set; }
    
    /// <summary>
    /// Gets or sets the total number of tasks completed by this worker.
    /// </summary>
    public int TasksCompleted { get; set; }
    
    /// <summary>
    /// Gets or sets the error rate as a ratio of failures to total operations.
    /// </summary>
    public double ErrorRate { get; set; }
    
    /// <summary>
    /// Gets or sets the average processing time in milliseconds for this worker.
    /// </summary>
    public double AverageProcessingTimeMs { get; set; }
}
