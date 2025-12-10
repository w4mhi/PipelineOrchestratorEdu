using System.Collections.Generic;
using System.Linq;

namespace PipelineOrchestrator.Models;

/// <summary>
/// Represents a stage in the pipeline with its workers and queue metrics.
/// </summary>
public class PipelineStage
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
    /// Gets or sets the total number of workers assigned to this stage.
    /// </summary>
    public int WorkerCount { get; set; }
    
    /// <summary>
    /// Gets or sets the current depth of the input queue for this stage.
    /// </summary>
    public int InputQueueDepth { get; set; }
    
    /// <summary>
    /// Gets or sets the current depth of the output queue for this stage.
    /// </summary>
    public int OutputQueueDepth { get; set; }
    
    /// <summary>
    /// Gets or sets the throughput rate in tasks per minute for this stage.
    /// </summary>
    public double ThroughputPerMinute { get; set; }
    
    /// <summary>
    /// Gets or sets the collection of workers assigned to this stage.
    /// </summary>
    public List<WorkerInfo> Workers { get; set; } = new();
    
    /// <summary>
    /// Gets the number of healthy workers in this stage.
    /// </summary>
    public int HealthyWorkerCount => Workers.Count(w => w.HealthStatus.State == HealthState.Healthy);
    
    /// <summary>
    /// Gets the number of workers currently processing tasks.
    /// </summary>
    public int BusyWorkerCount => Workers.Count(w => w.IsBusy);
    
    /// <summary>
    /// Gets the number of idle workers that are not unhealthy.
    /// </summary>
    public int IdleWorkerCount => Workers.Count(w => w.IsIdle && w.HealthStatus.State != HealthState.Unhealthy);
}
