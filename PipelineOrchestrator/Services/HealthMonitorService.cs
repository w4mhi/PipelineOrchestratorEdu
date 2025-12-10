using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PipelineOrchestrator.Models;

namespace PipelineOrchestrator.Services;

/// <summary>
/// Background service that monitors worker health by tracking heartbeats and updating health states.
/// </summary>
public class HealthMonitorService : BackgroundService, IHealthMonitor
{
    private readonly PipelineConfig config;
    private readonly IPipelineOrchestrator orchestrator;
    private readonly ILogger<HealthMonitorService> logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="HealthMonitorService"/> class.
    /// </summary>
    /// <param name="config">The pipeline configuration.</param>
    /// <param name="orchestrator">The pipeline orchestrator.</param>
    /// <param name="logger">The logger instance.</param>
    public HealthMonitorService(
        IOptions<PipelineConfig> config,
        IPipelineOrchestrator orchestrator,
        ILogger<HealthMonitorService> logger)
    {
        this.config = config.Value;
        this.orchestrator = orchestrator;
        this.logger = logger;
    }

    /// <summary>
    /// Executes the health monitoring service, periodically checking worker heartbeats.
    /// </summary>
    /// <param name="stoppingToken">Token to signal cancellation.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        this.logger.LogInformation("Health Monitor Service started");
        
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(this.config.Health.HealthCheckIntervalMs, stoppingToken);
                
                // Skip health checks during shutdown
                PipelineState currentState = this.orchestrator.GetPipelineState();
                if (currentState == PipelineState.ShuttingDown || currentState == PipelineState.Stopped)
                {
                    this.logger.LogDebug("Skipping health checks - pipeline state: {State}", currentState);
                    continue;
                }
                
                // Monitor all workers from orchestrator
                IEnumerable<WorkerInfo> workers = await this.orchestrator.GetWorkersAsync();
                foreach (WorkerInfo worker in workers)
                {
                    await this.CheckWorkerHealthAsync(worker);
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                this.logger.LogError(ex, "Error in health monitor");
            }
        }
        
        this.logger.LogInformation("Health Monitor Service stopped");
    }

    private async Task CheckWorkerHealthAsync(WorkerInfo worker)
    {
        TimeSpan timeSinceHeartbeat = DateTime.UtcNow - worker.LastHeartbeatAt;
        
        // If no heartbeat for 15+ seconds (3 missed heartbeats), mark unhealthy
        if (timeSinceHeartbeat.TotalSeconds > this.config.Health.HealthCheckTimeoutSeconds && worker.HealthStatus.State != HealthState.Unhealthy)
        {
            await this.UpdateHealthStatusAsync(worker.WorkerId, HealthState.Unhealthy);
        }
    }

    public Task TrackWorkerHealthAsync(WorkerInfo worker)
    {
        // No longer needed - workers are tracked in orchestrator
        return Task.CompletedTask;
    }

    public async Task<HealthStatus?> GetWorkerHealthAsync(string workerId)
    {
        WorkerInfo? worker = await this.orchestrator.GetWorkerAsync(workerId);
        return worker?.HealthStatus;
    }

    public async Task UpdateHealthStatusAsync(string workerId, HealthState newState)
    {
        WorkerInfo? worker = await this.orchestrator.GetWorkerAsync(workerId);
        if (worker != null)
        {
            HealthState oldState = worker.HealthStatus.State;
            worker.HealthStatus.State = newState;
            worker.HealthStatus.LastTransitionAt = DateTime.UtcNow;
            
            // Update circuit breaker state
            worker.HealthStatus.CircuitBreakerState = newState switch
            {
                HealthState.Healthy => CircuitBreakerState.Closed,
                HealthState.Degraded => CircuitBreakerState.HalfOpen,
                HealthState.Unhealthy => CircuitBreakerState.Open,
                _ => worker.HealthStatus.CircuitBreakerState
            };

            this.logger.LogInformation("Worker {WorkerId} health changed: {OldState} -> {NewState}",
                workerId, oldState, newState);
        }
    }

    public async Task UpdateHealthStatusAsync(string workerId, HealthState state, CircuitBreakerState circuitState)
    {
        WorkerInfo? worker = await this.orchestrator.GetWorkerAsync(workerId);
        if (worker != null)
        {
            worker.HealthStatus.State = state;
            worker.HealthStatus.CircuitBreakerState = circuitState;
            worker.HealthStatus.LastTransitionAt = DateTime.UtcNow;

            this.logger.LogInformation("Worker {WorkerId} health updated: {State}, Circuit: {CircuitState}",
                workerId, state, circuitState);
        }
    }

    public async Task TrackWorkerHealthAsync(string workerId, bool success, double responseTimeMs)
    {
        WorkerInfo? worker = await this.orchestrator.GetWorkerAsync(workerId);
        if (worker != null)
        {
            worker.LastHeartbeatAt = DateTime.UtcNow;
            worker.AverageProcessingTimeMs = (worker.AverageProcessingTimeMs * 0.9) + (responseTimeMs * 0.1);

            if (!success)
            {
                worker.HealthStatus.ConsecutiveFailures++;
            }
            else
            {
                worker.HealthStatus.ConsecutiveFailures = 0;
            }
        }
    }

    public async Task<bool> ShouldAttemptRecoveryAsync(string workerId)
    {
        WorkerInfo? worker = await this.orchestrator.GetWorkerAsync(workerId);
        if (worker != null)
        {
            return worker.HealthStatus.CircuitBreakerState == CircuitBreakerState.HalfOpen;
        }

        return false;
    }

    public async Task InitiateRecoveryAsync(string workerId)
    {
        WorkerInfo? worker = await this.orchestrator.GetWorkerAsync(workerId);
        if (worker != null)
        {
            worker.HealthStatus.State = HealthState.Degraded;
            worker.HealthStatus.CircuitBreakerState = CircuitBreakerState.HalfOpen;
            worker.HealthStatus.ConsecutiveFailures = 0;

            this.logger.LogInformation("Recovery initiated for worker {WorkerId}", workerId);
        }
    }
}
