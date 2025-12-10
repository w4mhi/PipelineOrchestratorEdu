using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using PipelineOrchestrator.Models;
using TaskStatus = PipelineOrchestrator.Models.TaskStatus;

namespace PipelineOrchestrator.Workers;

/// <summary>
/// Action for processing tasks (calculating prime numbers).
/// </summary>
public class ProcessTaskAction : IWorkerAction
{
    public async Task ExecuteAsync(WorkerContext context, CancellationToken cancellationToken)
    {
        PipelineTask? task = await this.RequestTaskWithRetryAsync(context, cancellationToken);
        if (task == null)
        {
            return;
        }

        await this.MarkWorkerBusyAsync(context);
        this.AssignTask(task, context);

        bool success = await this.ProcessTask(task, context, cancellationToken);
        if (success)
        {
            await this.CompleteTaskAsync(task, context, cancellationToken);
        }
        else
        {
            await this.HandleTaskFailure(task, context);
        }

        await this.MarkWorkerIdleAsync(context);
    }

    private async Task<PipelineTask?> RequestTaskWithRetryAsync(WorkerContext context, CancellationToken cancellationToken)
    {
        return await context.RetryPipeline.ExecuteAsync(
            async ct => await context.Orchestrator.RequestTaskAsync(context.WorkerId),
            cancellationToken);
    }

    private async Task MarkWorkerBusyAsync(WorkerContext context)
    {
        await context.Orchestrator.UpdateWorkerBusyStatusAsync(context.WorkerInfo.WorkerId, true);
    }

    private void AssignTask(PipelineTask task, WorkerContext context)
    {
        task.AssignedAt = DateTime.UtcNow;
        task.AssignedWorkerId = context.WorkerInfo.WorkerId;
        task.Status = TaskStatus.Assigned;
        context.WorkerInfo.CurrentTask = task;
        context.WorkerInfo.LastHeartbeatAt = DateTime.UtcNow;

        context.Logger.LogDebug(
            "Worker {WorkerId} processing task {TaskId}",
            context.WorkerInfo.WorkerId,
            task.TaskId);
    }

    private async Task CompleteTaskAsync(
        PipelineTask task,
        WorkerContext context,
        CancellationToken cancellationToken)
    {
        this.UpdateTaskCompletionMetrics(task, context);
        context.MetricsCollector?.RecordThroughput(context.StageId, 1);

        bool writeSuccess = await context.Orchestrator.WriteToOutputQueueAsync(
            task,
            context.StageId,
            context.Config.Queue.QueueWriteTimeoutMs,
            cancellationToken);

        await this.UpdateHealthAfterCompletionAsync(writeSuccess, context);

        context.Logger.LogInformation(
            "Worker {WorkerId} completed task {TaskId}",
            context.WorkerInfo.WorkerId,
            task.TaskId);
    }

    private void UpdateTaskCompletionMetrics(PipelineTask task, WorkerContext context)
    {
        task.CompletedAt = DateTime.UtcNow;
        task.Status = TaskStatus.Completed;
        context.WorkerInfo.TasksCompletedCount++;
        context.WorkerInfo.HealthStatus.LastSuccessAt = DateTime.UtcNow;
        context.WorkerInfo.HealthStatus.ConsecutiveFailures = 0;
    }

    private async Task UpdateHealthAfterCompletionAsync(bool writeSuccess, WorkerContext context)
    {
        if (!writeSuccess && context.HealthMonitor != null)
        {
            context.Logger.LogWarning(
                "Worker {WorkerId} blocked on queue write - marking DEGRADED",
                context.WorkerInfo.WorkerId);
            await context.HealthMonitor.UpdateHealthStatusAsync(
                context.WorkerInfo.WorkerId,
                HealthState.Degraded,
                CircuitBreakerState.HalfOpen);
        }

        if (context.HealthMonitor != null && context.WorkerInfo.HealthStatus.State != HealthState.Healthy)
        {
            await context.HealthMonitor.UpdateHealthStatusAsync(
                context.WorkerInfo.WorkerId,
                HealthState.Healthy,
                CircuitBreakerState.Closed);
        }
    }

    private async Task MarkWorkerIdleAsync(WorkerContext context)
    {
        await context.Orchestrator.UpdateWorkerBusyStatusAsync(context.WorkerInfo.WorkerId, false);
        context.WorkerInfo.CurrentTask = null;
    }

    private async Task<bool> ProcessTask(PipelineTask task, WorkerContext context, CancellationToken cancellationToken)
    {
        if (context.Random.NextDouble() < context.Config.Health.WorkerFailureProbability)
        {
            return false;
        }

        int delayPerNumber = context.Capability == WorkerCapability.Slow 
            ? context.Random.Next(context.MinDelayMs, context.MaxDelayMs) 
            : 0;

        List<int> primes = await this.FindPrimesAsync(
            task.ComputationalRange.Start, 
            task.ComputationalRange.End, 
            delayPerNumber,
            context,
            cancellationToken);
            
        task.Result = new TaskResult
        {
            PrimeCount = primes.Count,
            Primes = primes.Take(context.Config.Tasks.MaxPrimesStored).ToList()
        };

        return true;
    }

    private async Task<List<int>> FindPrimesAsync(
        int start, 
        int end, 
        int delayPerNumber,
        WorkerContext context,
        CancellationToken cancellationToken)
    {
        List<int> primes = new();
        
        for (int i = Math.Max(2, start); i <= end && primes.Count < context.Config.Tasks.MaxPrimesCalculated; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            
            if (this.IsPrime(i, cancellationToken))
            {
                primes.Add(i);
                
                if (delayPerNumber > 0)
                {
                    await Task.Delay(delayPerNumber, cancellationToken);
                }
            }
        }
        
        return primes;
    }

    private bool IsPrime(int number, CancellationToken cancellationToken = default)
    {
        if (number < 2) return false;
        if (number == 2) return true;
        if (number % 2 == 0) return false;

        for (int i = 3; i * i <= number; i += 2)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (number % i == 0) return false;
        }
        return true;
    }

    private async Task HandleTaskFailure(PipelineTask task, WorkerContext context)
    {
        this.UpdateFailureMetrics(task, context);
        await this.UpdateHealthAfterFailureAsync(context);
        await this.HandleTaskRetryOrDeadLetterAsync(task, context);

        context.Logger.LogWarning(
            "Worker {WorkerId} failed task {TaskId} (retry {RetryCount}) - Consecutive failures: {Failures}",
            context.WorkerInfo.WorkerId,
            task.TaskId,
            task.RetryCount,
            context.WorkerInfo.HealthStatus.ConsecutiveFailures);
    }

    private void UpdateFailureMetrics(PipelineTask task, WorkerContext context)
    {
        task.Status = TaskStatus.Failed;
        task.RetryCount++;
        context.WorkerInfo.TotalErrorCount++;
        context.WorkerInfo.HealthStatus.ConsecutiveFailures++;
        context.WorkerInfo.HealthStatus.LastFailureAt = DateTime.UtcNow;
    }

    private async Task UpdateHealthAfterFailureAsync(WorkerContext context)
    {
        if (context.HealthMonitor == null)
        {
            return;
        }

        if (context.WorkerInfo.HealthStatus.ConsecutiveFailures >= 3)
        {
            context.Logger.LogWarning(
                "Worker {WorkerId} marking as UNHEALTHY due to {Failures} consecutive failures",
                context.WorkerInfo.WorkerId,
                context.WorkerInfo.HealthStatus.ConsecutiveFailures);
            await context.HealthMonitor.UpdateHealthStatusAsync(
                context.WorkerInfo.WorkerId,
                HealthState.Unhealthy,
                CircuitBreakerState.Open);
        }
        else if (context.WorkerInfo.HealthStatus.ConsecutiveFailures >= 1)
        {
            context.Logger.LogWarning(
                "Worker {WorkerId} marking as DEGRADED due to {Failures} consecutive failures",
                context.WorkerInfo.WorkerId,
                context.WorkerInfo.HealthStatus.ConsecutiveFailures);
            await context.HealthMonitor.UpdateHealthStatusAsync(
                context.WorkerInfo.WorkerId,
                HealthState.Degraded,
                CircuitBreakerState.HalfOpen);
        }
    }

    private async Task HandleTaskRetryOrDeadLetterAsync(PipelineTask task, WorkerContext context)
    {
        if (task.RetryCount >= context.Config.Tasks.MaxTaskRetries)
        {
            await context.Orchestrator.AddToDeadLetterQueueAsync(task);
        }
        else
        {
            await context.Orchestrator.EnqueueTaskAsync(task, context.StageId);
        }
    }
}
