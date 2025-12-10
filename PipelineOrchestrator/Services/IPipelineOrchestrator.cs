using System.Collections.Generic;
using System.Threading.Tasks;
using PipelineOrchestrator.Models;

namespace PipelineOrchestrator.Services;

/// <summary>
/// Defines core operations for orchestrating the pipeline, managing workers, tasks, and queues.
/// </summary>
public interface IPipelineOrchestrator
{
    /// <summary>
    /// Registers a new worker with the pipeline.
    /// </summary>
    /// <param name="worker">The worker information to register.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    Task RegisterWorkerAsync(WorkerInfo worker);
    
    /// <summary>
    /// Deregisters a worker from the pipeline.
    /// </summary>
    /// <param name="workerId">The unique identifier of the worker to deregister.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    Task DeregisterWorkerAsync(string workerId);
    
    /// <summary>
    /// Retrieves information about a specific worker.
    /// </summary>
    /// <param name="workerId">The unique identifier of the worker.</param>
    /// <returns>The worker information, or null if not found.</returns>
    Task<WorkerInfo?> GetWorkerAsync(string workerId);
    
    /// <summary>
    /// Retrieves all workers assigned to a specific stage.
    /// </summary>
    /// <param name="stageId">The stage identifier.</param>
    /// <returns>A collection of workers in the specified stage.</returns>
    Task<IEnumerable<WorkerInfo>> GetWorkersByStageAsync(StageId stageId);
    
    /// <summary>
    /// Retrieves all registered workers across all stages.
    /// </summary>
    /// <returns>A collection of all workers.</returns>
    Task<IEnumerable<WorkerInfo>> GetWorkersAsync();
    
    /// <summary>
    /// Gets the current queue depth for Stage 2 (Processor).
    /// </summary>
    /// <returns>The number of tasks in the Stage 2 input queue.</returns>
    Task<int> GetStage2QueueDepthAsync();
    
    /// <summary>
    /// Enqueues a task to the specified stage's input queue.
    /// </summary>
    /// <param name="task">The task to enqueue.</param>
    /// <param name="targetStage">The target stage identifier.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    Task EnqueueTaskAsync(PipelineTask task, StageId targetStage);
    
    /// <summary>
    /// Dequeues a task from the specified stage's input queue.
    /// </summary>
    /// <param name="sourceStage">The source stage identifier.</param>
    /// <returns>The dequeued task, or null if the queue is empty.</returns>
    Task<PipelineTask?> DequeueTaskAsync(StageId sourceStage);
    
    /// <summary>
    /// Updates the health status of a worker.
    /// </summary>
    /// <param name="workerId">The unique identifier of the worker.</param>
    /// <param name="healthStatus">The new health status.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    Task UpdateWorkerHealthAsync(string workerId, HealthStatus healthStatus);
    
    /// <summary>
    /// Records a pipeline event for auditing and monitoring.
    /// </summary>
    /// <param name="evt">The event to record.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    Task RecordEventAsync(PipelineEvent evt);
    
    /// <summary>
    /// Retrieves the most recent pipeline events.
    /// </summary>
    /// <param name="count">The maximum number of events to retrieve.</param>
    /// <returns>A collection of recent events.</returns>
    Task<IEnumerable<PipelineEvent>> GetRecentEventsAsync(int count);
    
    /// <summary>
    /// Retrieves information about a specific pipeline stage.
    /// </summary>
    /// <param name="stageId">The stage identifier.</param>
    /// <returns>The stage information, or null if not found.</returns>
    Task<PipelineStage?> GetStageAsync(StageId stageId);
    
    /// <summary>
    /// Adds a failed task to the dead letter queue after maximum retries.
    /// </summary>
    /// <param name="task">The task to add to the dead letter queue.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    Task AddToDeadLetterQueueAsync(PipelineTask task);

    /// <summary>
    /// Writes a task to the output queue of a stage, waiting up to the provided timeout for space.
    /// </summary>
    /// <param name="task">Task to enqueue.</param>
    /// <param name="stage">Stage output queue to target.</param>
    /// <param name="timeoutMs">Timeout in milliseconds before giving up.</param>
    /// <param name="cancellationToken">Optional cancellation token.</param>
    /// <returns>True when enqueued; false when timed out or cancelled.</returns>
    Task<bool> WriteToOutputQueueAsync(
        PipelineTask task,
        StageId stage,
        int timeoutMs,
        System.Threading.CancellationToken cancellationToken = default);

    /// <summary>
    /// Writes a task to the output queue of a stage without a timeout.
    /// </summary>
    /// <param name="task">Task to enqueue.</param>
    /// <param name="stage">Stage output queue to target.</param>
    /// <param name="cancellationToken">Optional cancellation token.</param>
    Task WriteToOutputQueueAsync(
        PipelineTask task,
        StageId stage,
        System.Threading.CancellationToken cancellationToken = default);
    
    /// <summary>
    /// Requests the next task for a worker based on intelligent scheduling.
    /// Assigns tasks based on worker health, current load, and task priority.
    /// </summary>
    /// <param name="workerId">The unique identifier of the requesting worker.</param>
    /// <returns>The assigned task, or null if no suitable task is available.</returns>
    Task<PipelineTask?> RequestTaskAsync(string workerId);
    
    /// <summary>
    /// Updates the busy status of a worker.
    /// </summary>
    /// <param name="workerId">The unique identifier of the worker.</param>
    /// <param name="isBusy">Whether the worker is currently processing a task.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    Task UpdateWorkerBusyStatusAsync(string workerId, bool isBusy);
    
    /// <summary>
    /// Initiates a graceful shutdown of the pipeline.
    /// </summary>
    /// <returns>A task representing the asynchronous operation.</returns>
    Task ShutdownPipelineAsync(System.Threading.CancellationToken cancellationToken = default);
    
    /// <summary>
    /// Restarts the pipeline after it has been stopped.
    /// </summary>
    /// <returns>A task representing the asynchronous operation.</returns>
    Task RestartPipelineAsync();
    
    /// <summary>
    /// Gets the current operational state of the pipeline.
    /// </summary>
    /// <returns>The current pipeline state.</returns>
    PipelineState GetPipelineState();
}
