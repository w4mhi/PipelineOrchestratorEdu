namespace PipelineOrchestrator.Models;

/// <summary>
/// Queue management configuration.
/// </summary>
public class QueueConfig
{
    public int InterStageTransferDelayMs { get; set; } = 500;
    public int BackpressureThreshold { get; set; } = 10;
    public int BackpressureResumeThreshold { get; set; } = 5;
    public int TaskDequeueDelayMs { get; set; } = 100;
    public int QueueWriteTimeoutMs { get; set; } = 3000;
}
