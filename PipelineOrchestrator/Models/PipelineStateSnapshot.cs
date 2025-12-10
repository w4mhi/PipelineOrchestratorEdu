using System;
using System.Collections.Generic;

namespace PipelineOrchestrator.Models;

/// <summary>
/// Represents a complete snapshot of the entire pipeline state at a specific point in time.
/// </summary>
public class PipelineStateSnapshot
{
    /// <summary>
    /// Gets or sets the timestamp when this snapshot was captured.
    /// </summary>
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    
    /// <summary>
    /// Gets or sets the current operational state of the pipeline.
    /// </summary>
    public PipelineState CurrentState { get; set; } = PipelineState.Running;
    
    /// <summary>
    /// Gets or sets the collection of stage snapshots.
    /// </summary>
    public List<PipelineStageSnapshot> Stages { get; set; } = new();
    
    /// <summary>
    /// Gets or sets the total throughput across all stages in tasks per minute.
    /// </summary>
    public double TotalThroughputPerMinute { get; set; }
    
    /// <summary>
    /// Gets or sets the total number of healthy workers across all stages.
    /// </summary>
    public int TotalHealthyWorkers { get; set; }
    
    /// <summary>
    /// Gets or sets the total number of unhealthy workers across all stages.
    /// </summary>
    public int TotalUnhealthyWorkers { get; set; }
    
    /// <summary>
    /// Gets or sets the stage ID of the identified bottleneck, if any.
    /// </summary>
    public StageId? BottleneckStageId { get; set; }
    
    /// <summary>
    /// Gets or sets a value indicating whether backpressure is currently active.
    /// </summary>
    public bool BackpressureActive { get; set; }
    
    /// <summary>
    /// Gets or sets the backpressure percentage based on queue depth relative to capacity (0-100).
    /// </summary>
    public double BackpressurePercentage { get; set; }
    
    /// <summary>
    /// Gets or sets the collection of recent pipeline events.
    /// </summary>
    public List<PipelineEvent> RecentEvents { get; set; } = new();
    
    /// <summary>
    /// Gets or sets the historical throughput data points.
    /// </summary>
    public List<ThroughputDataPoint> ThroughputHistory { get; set; } = new();
}
