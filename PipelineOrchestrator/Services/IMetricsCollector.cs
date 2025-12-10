using System.Collections.Generic;
using System.Threading.Tasks;
using PipelineOrchestrator.Models;

namespace PipelineOrchestrator.Services;

/// <summary>
/// Defines operations for collecting and analyzing pipeline metrics.
/// </summary>
public interface IMetricsCollector
{
    /// <summary>
    /// Collects a complete snapshot of the current pipeline state.
    /// </summary>
    /// <returns>A snapshot containing the current state of all pipeline components.</returns>
    Task<PipelineStateSnapshot> CollectCurrentStateAsync();
    
    /// <summary>
    /// Calculates the throughput rate for a specific stage.
    /// </summary>
    /// <param name="stageId">The stage identifier.</param>
    /// <returns>The throughput rate in tasks per minute.</returns>
    Task<double> CalculateThroughputAsync(StageId stageId);
    
    /// <summary>
    /// Gets the average completion time grouped by task priority.
    /// </summary>
    /// <returns>A dictionary mapping priority levels to average completion times.</returns>
    Task<Dictionary<TaskPriority, double>> GetAverageCompletionTimeByPriorityAsync();
    
    /// <summary>
    /// Identifies the stage that is currently the bottleneck in the pipeline.
    /// </summary>
    /// <returns>The stage ID of the bottleneck, or null if no bottleneck is detected.</returns>
    Task<StageId?> IdentifyBottleneckAsync();
    
    /// <summary>
    /// Records the completion of a task for metrics tracking.
    /// </summary>
    /// <param name="taskId">The unique identifier of the task.</param>
    /// <param name="priority">The priority level of the task.</param>
    /// <param name="durationMs">The task duration in milliseconds.</param>
    void RecordTaskCompletion(string taskId, TaskPriority priority, double durationMs);
    
    /// <summary>
    /// Records throughput data for historical tracking.
    /// </summary>
    /// <param name="throughput">The throughput value to record.</param>
    void RecordThroughput(double throughput);
    
    /// <summary>
    /// Records throughput data for a specific stage.
    /// </summary>
    /// <param name="stageId">The stage identifier.</param>
    /// <param name="tasksCompleted">Number of tasks completed.</param>
    void RecordThroughput(StageId stageId, int tasksCompleted);
    
    /// <summary>
    /// Clears the throughput history (used during pipeline shutdown).
    /// </summary>
    void ClearThroughputHistory();
}
