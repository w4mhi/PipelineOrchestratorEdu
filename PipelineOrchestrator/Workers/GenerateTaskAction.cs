using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using PipelineOrchestrator.Models;
using TaskStatus = PipelineOrchestrator.Models.TaskStatus;

namespace PipelineOrchestrator.Workers;

/// <summary>
/// Action for generating tasks and writing them to output queue.
/// </summary>
public class GenerateTaskAction : IWorkerAction
{
    public async Task ExecuteAsync(WorkerContext context, CancellationToken cancellationToken)
    {
        if (this.IsShuttingDown(context))
        {
            await Task.Delay(context.Config.General.ShutdownIdleDelayMs, cancellationToken);
            return;
        }

        context.WorkerInfo.LastHeartbeatAt = DateTime.UtcNow;

        PipelineTask task = this.GenerateTask(context);
        bool blocked = await this.WriteGeneratedTaskAsync(context, task, cancellationToken);
        await this.RecoverToHealthyAsync(context, blocked);

        context.MetricsCollector?.RecordThroughput(context.StageId, 1);

        context.Logger.LogInformation(
            "Worker {WorkerId} created task {TaskId} (Priority: {Priority})",
            context.WorkerId,
            task.TaskId,
            task.Priority);

        await this.DelayBeforeNextTaskAsync(context, cancellationToken);
    }

    private bool IsShuttingDown(WorkerContext context)
    {
        PipelineState pipelineState = context.Orchestrator.GetPipelineState();
        return pipelineState == PipelineState.ShuttingDown || pipelineState == PipelineState.Stopped;
    }

    private PipelineTask GenerateTask(WorkerContext context)
    {
        TaskPriority[] priorities = new[] { TaskPriority.High, TaskPriority.Medium, TaskPriority.Low };
        TaskPriority priority = priorities[context.Random.Next(priorities.Length)];

        ComputationalRange range = priority switch
        {
            TaskPriority.High => new ComputationalRange { Start = 1, End = context.Config.Tasks.HighPriorityRangeEnd },
            TaskPriority.Medium => new ComputationalRange { Start = 1, End = context.Config.Tasks.MediumPriorityRangeEnd },
            TaskPriority.Low => new ComputationalRange { Start = 1, End = context.Config.Tasks.LowPriorityRangeEnd },
            _ => new ComputationalRange { Start = 1, End = context.Config.Tasks.LowPriorityRangeEnd }
        };

        return new PipelineTask
        {
            Priority = priority,
            ComputationalRange = range,
            CreatedAt = DateTime.UtcNow,
            Status = TaskStatus.Pending
        };
    }

    private async Task<bool> WriteGeneratedTaskAsync(
        WorkerContext context,
        PipelineTask task,
        CancellationToken cancellationToken)
    {
        Task writeTask = context.Orchestrator.WriteToOutputQueueAsync(task, context.StageId, cancellationToken);
        Task timeoutTask = Task.Delay(context.Config.Queue.QueueWriteTimeoutMs, cancellationToken);
        Task completedTask = await Task.WhenAny(writeTask, timeoutTask);

        if (completedTask == timeoutTask && !writeTask.IsCompleted)
        {
            if (context.HealthMonitor != null)
            {
                context.Logger.LogWarning(
                    "Worker {WorkerId} blocked on queue write - marking UNHEALTHY",
                    context.WorkerId);
                await context.HealthMonitor.UpdateHealthStatusAsync(
                    context.WorkerId,
                    HealthState.Unhealthy,
                    CircuitBreakerState.Open);
            }

            await writeTask;
            return true;
        }

        await writeTask;
        return false;
    }

    private async Task RecoverToHealthyAsync(WorkerContext context, bool wasBlocked)
    {
        if (context.HealthMonitor == null)
        {
            return;
        }

        if (!wasBlocked && context.WorkerInfo.HealthStatus.State == HealthState.Healthy)
        {
            return;
        }

        await context.HealthMonitor.UpdateHealthStatusAsync(
            context.WorkerId,
            HealthState.Healthy,
            CircuitBreakerState.Closed);
    }

    private async Task DelayBeforeNextTaskAsync(WorkerContext context, CancellationToken cancellationToken)
    {
        int delay = context.Random.Next(context.MinDelayMs, context.MaxDelayMs);
        await Task.Delay(delay, cancellationToken);
    }
}
