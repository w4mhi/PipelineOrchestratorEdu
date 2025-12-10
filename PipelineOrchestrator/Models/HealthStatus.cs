using System;

namespace PipelineOrchestrator.Models;

/// <summary>
/// Tracks the health status and failure history of a worker.
/// </summary>
public class HealthStatus
{
    /// <summary>
    /// Gets or sets the current health state of the worker.
    /// </summary>
    public HealthState State { get; set; } = HealthState.Healthy;
    
    /// <summary>
    /// Gets or sets the average response time in milliseconds.
    /// </summary>
    public double ResponseTimeMs { get; set; }
    
    /// <summary>
    /// Gets or sets the number of consecutive failures.
    /// </summary>
    public int ConsecutiveFailures { get; set; }
    
    /// <summary>
    /// Gets or sets the timestamp of the last successful operation.
    /// </summary>
    public DateTime? LastSuccessAt { get; set; }
    
    /// <summary>
    /// Gets or sets the timestamp of the last failure.
    /// </summary>
    public DateTime? LastFailureAt { get; set; }
    
    /// <summary>
    /// Gets or sets the timestamp when the health state last changed.
    /// </summary>
    public DateTime LastTransitionAt { get; set; } = DateTime.UtcNow;
    
    /// <summary>
    /// Gets or sets the current circuit breaker state for this worker.
    /// </summary>
    public CircuitBreakerState CircuitBreakerState { get; set; } = CircuitBreakerState.Closed;
}
