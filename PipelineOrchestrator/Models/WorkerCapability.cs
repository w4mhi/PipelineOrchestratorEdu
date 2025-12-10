namespace PipelineOrchestrator.Models;

/// <summary>
/// Represents the processing capability level of a worker.
/// </summary>
public enum WorkerCapability
{
    /// <summary>
    /// Worker with fast processing speed (2-3 seconds).
    /// </summary>
    Fast,
    
    /// <summary>
    /// Worker with medium processing speed (4-6 seconds).
    /// </summary>
    Medium,
    
    /// <summary>
    /// Worker with slow processing speed (7-10 seconds).
    /// </summary>
    Slow,
    
    /// <summary>
    /// Capability level does not apply to this worker type.
    /// </summary>
    NotApplicable
}
