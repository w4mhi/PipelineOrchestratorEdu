using System;

namespace PipelineOrchestrator.Models;

/// <summary>
/// Represents a task to be processed through the pipeline stages.
/// </summary>
public class PipelineTask
{
    /// <summary>
    /// Gets or sets the unique identifier for the task.
    /// </summary>
    public string TaskId { get; set; } = Guid.NewGuid().ToString();
    
    /// <summary>
    /// Gets or sets the priority level of the task.
    /// </summary>
    public TaskPriority Priority { get; set; }
    
    /// <summary>
    /// Gets or sets the computational range for prime number calculation.
    /// </summary>
    public ComputationalRange ComputationalRange { get; set; } = new();
    
    /// <summary>
    /// Gets or sets the timestamp when the task was created.
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    
    /// <summary>
    /// Gets or sets the timestamp when the task was assigned to a worker.
    /// </summary>
    public DateTime? AssignedAt { get; set; }
    
    /// <summary>
    /// Gets or sets the timestamp when the task was completed.
    /// </summary>
    public DateTime? CompletedAt { get; set; }
    
    /// <summary>
    /// Gets or sets the identifier of the worker assigned to process this task.
    /// </summary>
    public string? AssignedWorkerId { get; set; }
    
    /// <summary>
    /// Gets or sets the current status of the task.
    /// </summary>
    public TaskStatus Status { get; set; } = TaskStatus.Pending;
    
    /// <summary>
    /// Gets or sets the result of the task processing.
    /// </summary>
    public TaskResult? Result { get; set; }
    
    /// <summary>
    /// Gets or sets the number of times this task has been retried.
    /// </summary>
    public int RetryCount { get; set; } = 0;
}
