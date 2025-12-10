namespace PipelineOrchestrator.Models;

/// <summary>
/// Health monitoring configuration.
/// </summary>
public class HealthConfig
{
    public int HealthCheckIntervalMs { get; set; } = 5000;
    public double HealthCheckJitterPercent { get; set; } = 10.0;
    public int MaxMissedHeartbeats { get; set; } = 3;
    public int HealthCheckTimeoutSeconds { get; set; } = 15;
    public double WorkerFailureProbability { get; set; } = 0.25;
    public int WorkerRecoveryDelayMs { get; set; } = 17500;
}
