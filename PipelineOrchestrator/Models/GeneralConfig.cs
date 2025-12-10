namespace PipelineOrchestrator.Models;

/// <summary>
/// General system configuration.
/// </summary>
public class GeneralConfig
{
    public int ErrorDelayMs { get; set; } = 1000;
    public int TaskGenerationIntervalMs { get; set; } = 2000;
    public int ConnectionTaskTimeoutSeconds { get; set; } = 5;
    public int DequeueTimeoutSeconds { get; set; } = 30;
    public int RetryMinDelayMs { get; set; } = 100;
    public int RetryMaxDelayMs { get; set; } = 5000;
    public int ShutdownDrainMaxWaitSeconds { get; set; } = 60;
    public int ShutdownDrainPollIntervalMs { get; set; } = 1000;
    public int ShutdownIdleDelayMs { get; set; } = 1000;
}
