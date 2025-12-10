using PipelineOrchestrator.Models;

namespace PipelineOrchestrator.Controllers;

/// <summary>
/// Request model for creating a new task.
/// </summary>
public class CreateTaskRequest
{
    /// <summary>
    /// Gets or sets the priority level for the task.
    /// </summary>
    public TaskPriority Priority { get; set; }

    /// <summary>
    /// Gets or sets the computational range for the task.
    /// </summary>
    public ComputationalRange ComputationalRange { get; set; } = new();
}
