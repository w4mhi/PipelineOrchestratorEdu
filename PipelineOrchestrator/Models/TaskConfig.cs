namespace PipelineOrchestrator.Models;

/// <summary>
/// Task configuration.
/// </summary>
public class TaskConfig
{
    public int MaxTaskRetries { get; set; } = 3;
    public int HighPriorityRangeEnd { get; set; } = 10000;
    public int MediumPriorityRangeEnd { get; set; } = 25000;
    public int LowPriorityRangeEnd { get; set; } = 50000;
    public int MaxPrimesStored { get; set; } = 100;
    public int MaxPrimesCalculated { get; set; } = 1000;
}
