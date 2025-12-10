using System;
using System.Collections.Generic;

namespace PipelineOrchestrator.Models;

/// <summary>
/// Represents an event that occurred in the pipeline for auditing and monitoring.
/// </summary>
public class PipelineEvent
{
    /// <summary>
    /// Gets or sets the unique identifier for this event.
    /// </summary>
    public string EventId { get; set; } = Guid.NewGuid().ToString();
    
    /// <summary>
    /// Gets or sets the timestamp when this event occurred.
    /// </summary>
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    
    /// <summary>
    /// Gets or sets the type of event.
    /// </summary>
    public EventType EventType { get; set; }
    
    /// <summary>
    /// Gets or sets the worker ID associated with this event, if applicable.
    /// </summary>
    public string? WorkerId { get; set; }
    
    /// <summary>
    /// Gets or sets the task ID associated with this event, if applicable.
    /// </summary>
    public string? TaskId { get; set; }
    
    /// <summary>
    /// Gets or sets a human-readable description of the event.
    /// </summary>
    public string Description { get; set; } = string.Empty;
    
    /// <summary>
    /// Gets or sets additional metadata associated with this event.
    /// </summary>
    public Dictionary<string, object> Metadata { get; set; } = new();
}

/// <summary>
/// Defines the types of events that can occur in the pipeline.
/// </summary>
public enum EventType
{
    /// <summary>
    /// A worker's health status has changed.
    /// </summary>
    WorkerHealthChange,
    
    /// <summary>
    /// A task has been assigned to a worker.
    /// </summary>
    TaskAssigned,
    
    /// <summary>
    /// A task has been completed successfully.
    /// </summary>
    TaskCompleted,
    
    /// <summary>
    /// A task has failed.
    /// </summary>
    TaskFailed,
    
    /// <summary>
    /// A load balancing decision was made.
    /// </summary>
    LoadBalancingDecision,
    
    /// <summary>
    /// Backpressure has been activated.
    /// </summary>
    BackpressureActivated,
    
    /// <summary>
    /// Backpressure has been deactivated.
    /// </summary>
    BackpressureDeactivated,
    
    /// <summary>
    /// A new worker has been registered.
    /// </summary>
    WorkerRegistered
}
