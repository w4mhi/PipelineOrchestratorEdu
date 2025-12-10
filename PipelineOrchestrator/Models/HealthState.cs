namespace PipelineOrchestrator.Models;

/// <summary>
/// Represents the health state of a worker in the pipeline.
/// </summary>
public enum HealthState
{
    /// <summary>
    /// Worker is operating normally.
    /// </summary>
    Healthy,
    
    /// <summary>
    /// Worker is experiencing issues but still functional.
    /// </summary>
    Degraded,
    
    /// <summary>
    /// Worker is not functioning properly.
    /// </summary>
    Unhealthy
}
