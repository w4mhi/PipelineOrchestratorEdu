namespace PipelineOrchestrator.Models;

/// <summary>
/// Monitoring and metrics configuration.
/// </summary>
public class MonitoringConfig
{
    public int SignalRBroadcastIntervalMs { get; set; } = 2000;
    public int MaxRecentEvents { get; set; } = 30;
    public int ThroughputHistorySeconds { get; set; } = 60;
    public int MaxCompletedTasksStored { get; set; } = 1000;
    public int MaxThroughputDataPoints { get; set; } = 30;
}
