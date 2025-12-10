namespace PipelineOrchestrator.Models;

/// <summary>
/// Represents the priority level of a pipeline task.
/// </summary>
public enum TaskPriority
{
    /// <summary>
    /// High priority tasks are processed first.
    /// </summary>
    High,
    
    /// <summary>
    /// Medium priority tasks are processed after high priority.
    /// </summary>
    Medium,
    
    /// <summary>
    /// Low priority tasks are processed last.
    /// </summary>
    Low
}
