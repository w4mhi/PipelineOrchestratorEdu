using System.Collections.Generic;

namespace PipelineOrchestrator.Models;

/// <summary>
/// Represents a point-in-time snapshot of a pipeline stage for monitoring purposes.
/// </summary>
public class PipelineStageSnapshot
{
    /// <summary>
    /// Gets or sets the unique identifier for this stage.
    /// </summary>
    public StageId StageId { get; set; }
    
    /// <summary>
    /// Gets or sets the name of this stage.
    /// </summary>
    public string Name { get; set; } = string.Empty;
    
    /// <summary>
    /// Gets or sets the total number of workers in this stage.
    /// </summary>
    public int WorkerCount { get; set; }
    
    /// <summary>
    /// Gets or sets the number of healthy workers in this stage.
    /// </summary>
    public int HealthyWorkerCount { get; set; }
    
    /// <summary>
    /// Gets or sets the current depth of the input queue.
    /// </summary>
    public int InputQueueDepth { get; set; }
    
    /// <summary>
    /// Gets or sets the maximum capacity of the input queue.
    /// </summary>
    public int InputQueueCapacity { get; set; }
    
    /// <summary>
    /// Gets or sets the current depth of the output queue.
    /// </summary>
    public int OutputQueueDepth { get; set; }
    
    /// <summary>
    /// Gets or sets the maximum capacity of the output queue.
    /// </summary>
    public int OutputQueueCapacity { get; set; }
    
    /// <summary>
    /// Gets or sets the throughput rate in tasks per minute.
    /// </summary>
    public double ThroughputPerMinute { get; set; }
    
    /// <summary>
    /// Gets or sets the input queue backpressure percentage (0-100).
    /// </summary>
    public double InputBackpressurePercentage { get; set; }
    
    /// <summary>
    /// Gets or sets the output queue backpressure percentage (0-100).
    /// </summary>
    public double OutputBackpressurePercentage { get; set; }
    
    /// <summary>
    /// Gets or sets the collection of worker snapshots for this stage.
    /// </summary>
    public List<WorkerSnapshot> Workers { get; set; } = new();
}
