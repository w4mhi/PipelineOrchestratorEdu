namespace PipelineOrchestrator.Models;

/// <summary>
/// Represents the current status of a pipeline task.
/// </summary>
public enum TaskStatus
{
    /// <summary>
    /// Task is waiting to be assigned to a worker.
    /// </summary>
    Pending,
    
    /// <summary>
    /// Task has been assigned to a worker and is being processed.
    /// </summary>
    Assigned,
    
    /// <summary>
    /// Task has been successfully completed.
    /// </summary>
    Completed,
    
    /// <summary>
    /// Task processing has failed.
    /// </summary>
    Failed
}
