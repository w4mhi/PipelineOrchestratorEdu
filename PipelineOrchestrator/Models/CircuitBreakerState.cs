namespace PipelineOrchestrator.Models;

/// <summary>
/// Represents the state of a circuit breaker for worker health management.
/// </summary>
public enum CircuitBreakerState
{
    /// <summary>
    /// Circuit is closed, requests flow normally.
    /// </summary>
    Closed,
    
    /// <summary>
    /// Circuit is open, requests are blocked to allow recovery.
    /// </summary>
    Open,
    
    /// <summary>
    /// Circuit is testing if the system has recovered.
    /// </summary>
    HalfOpen
}
