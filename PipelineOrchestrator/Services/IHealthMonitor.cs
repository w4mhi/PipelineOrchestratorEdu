using System.Threading.Tasks;
using PipelineOrchestrator.Models;

namespace PipelineOrchestrator.Services;

/// <summary>
/// Defines operations for monitoring and managing worker health status.
/// </summary>
public interface IHealthMonitor
{
    /// <summary>
    /// Tracks the health of a worker based on operation outcome.
    /// </summary>
    /// <param name="workerId">The unique identifier of the worker.</param>
    /// <param name="success">Indicates whether the operation was successful.</param>
    /// <param name="responseTimeMs">The response time in milliseconds.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    Task TrackWorkerHealthAsync(string workerId, bool success, double responseTimeMs);
    
    /// <summary>
    /// Retrieves the current health status of a worker.
    /// </summary>
    /// <param name="workerId">The unique identifier of the worker.</param>
    /// <returns>The health status of the worker, or null if not found.</returns>
    Task<HealthStatus?> GetWorkerHealthAsync(string workerId);
    
    /// <summary>
    /// Updates the health state and circuit breaker state of a worker.
    /// </summary>
    /// <param name="workerId">The unique identifier of the worker.</param>
    /// <param name="state">The new health state.</param>
    /// <param name="circuitState">The new circuit breaker state.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    Task UpdateHealthStatusAsync(string workerId, HealthState state, CircuitBreakerState circuitState);
    
    /// <summary>
    /// Determines whether a worker should attempt recovery from an unhealthy state.
    /// </summary>
    /// <param name="workerId">The unique identifier of the worker.</param>
    /// <returns>True if recovery should be attempted; otherwise, false.</returns>
    Task<bool> ShouldAttemptRecoveryAsync(string workerId);
    
    /// <summary>
    /// Initiates the recovery process for an unhealthy worker.
    /// </summary>
    /// <param name="workerId">The unique identifier of the worker.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    Task InitiateRecoveryAsync(string workerId);
}
