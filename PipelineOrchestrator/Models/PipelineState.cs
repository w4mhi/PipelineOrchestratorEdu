namespace PipelineOrchestrator.Models;

/// <summary>
/// Represents the current operational state of the pipeline.
/// </summary>
public enum PipelineState
{
    /// <summary>
    /// Pipeline is running and processing tasks.
    /// </summary>
    Running,
    
    /// <summary>
    /// Pipeline is in the process of shutting down.
    /// </summary>
    ShuttingDown,
    
    /// <summary>
    /// Pipeline is stopped and not processing tasks.
    /// </summary>
    Stopped
}
