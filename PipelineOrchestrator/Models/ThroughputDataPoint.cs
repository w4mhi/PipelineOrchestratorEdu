using System;

namespace PipelineOrchestrator.Models;

/// <summary>
/// Represents a data point capturing pipeline throughput at a specific moment in time.
/// </summary>
public class ThroughputDataPoint
{
    /// <summary>
    /// Gets or sets the timestamp when this data point was captured.
    /// </summary>
    public DateTime Timestamp { get; set; }
    
    /// <summary>
    /// Gets or sets the number of tasks completed at this data point.
    /// </summary>
    public int TasksCompleted { get; set; }
}
