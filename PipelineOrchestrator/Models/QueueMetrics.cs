using System;

namespace PipelineOrchestrator.Models;

/// <summary>
/// Represents metrics and statistics for a task queue in the pipeline.
/// </summary>
public class QueueMetrics
{
    /// <summary>
    /// Gets or sets the unique identifier for this queue.
    /// </summary>
    public string QueueId { get; set; } = string.Empty;
    
    /// <summary>
    /// Gets or sets the current number of items in the queue.
    /// </summary>
    public int CurrentDepth { get; set; }
    
    /// <summary>
    /// Gets or sets the maximum depth this queue has reached.
    /// </summary>
    public int MaxDepth { get; set; }
    
    /// <summary>
    /// Gets or sets the total number of items enqueued over the queue's lifetime.
    /// </summary>
    public long EnqueueCount { get; set; }
    
    /// <summary>
    /// Gets or sets the total number of items dequeued over the queue's lifetime.
    /// </summary>
    public long DequeueCount { get; set; }
    
    /// <summary>
    /// Gets or sets the average wait time in milliseconds for items in this queue.
    /// </summary>
    public double AverageWaitTimeMs { get; set; }
    
    /// <summary>
    /// Gets or sets the timestamp of the last enqueue operation.
    /// </summary>
    public DateTime? LastEnqueueAt { get; set; }
    
    /// <summary>
    /// Gets or sets the timestamp of the last dequeue operation.
    /// </summary>
    public DateTime? LastDequeueAt { get; set; }
    
    /// <summary>
    /// Gets a value indicating whether this queue is currently empty.
    /// </summary>
    public bool IsEmpty => CurrentDepth == 0;
}
