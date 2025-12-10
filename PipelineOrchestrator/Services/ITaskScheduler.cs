using System.Collections.Generic;
using PipelineOrchestrator.Models;

namespace PipelineOrchestrator.Services;

/// <summary>
/// Defines operations for task scheduling and worker assignment.
/// </summary>
public interface ITaskScheduler
{
    /// <summary>
    /// Selects the most appropriate worker for a task based on priority and capability.
    /// </summary>
    /// <param name="task">The task to assign.</param>
    /// <param name="availableWorkers">The collection of available workers.</param>
    /// <returns>The selected worker, or null if no suitable worker is available.</returns>
    WorkerInfo? SelectWorkerForTask(PipelineTask task, IEnumerable<WorkerInfo> availableWorkers);
    
    /// <summary>
    /// Assigns a task to a specific worker.
    /// </summary>
    /// <param name="task">The task to assign.</param>
    /// <param name="worker">The worker to assign the task to.</param>
    void AssignTask(PipelineTask task, WorkerInfo worker);
    
    /// <summary>
    /// Marks a task as completed and records the result.
    /// </summary>
    /// <param name="taskId">The unique identifier of the task.</param>
    /// <param name="workerId">The unique identifier of the worker.</param>
    /// <param name="result">The task execution result.</param>
    void CompleteTask(string taskId, string workerId, TaskResult result);
    
    /// <summary>
    /// Marks a task as failed with a reason.
    /// </summary>
    /// <param name="taskId">The unique identifier of the task.</param>
    /// <param name="workerId">The unique identifier of the worker.</param>
    /// <param name="reason">The failure reason.</param>
    void FailTask(string taskId, string workerId, string reason);
}
