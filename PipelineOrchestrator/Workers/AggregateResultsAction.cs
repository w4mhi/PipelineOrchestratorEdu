using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using PipelineOrchestrator.Models;

namespace PipelineOrchestrator.Workers;

/// <summary>
/// Action for aggregating results (calculating Fibonacci numbers).
/// </summary>
public class AggregateResultsAction : IWorkerAction
{
    public async Task ExecuteAsync(WorkerContext context, CancellationToken cancellationToken)
    {
        context.WorkerInfo.LastHeartbeatAt = DateTime.UtcNow;

        PipelineTask? task = await this.DequeueWithRetryAsync(context, cancellationToken);
        if (task == null)
        {
            return;
        }

        int delayPerNumber = context.MaxDelayMs > 0
            ? context.Random.Next(context.MinDelayMs, context.MaxDelayMs)
            : 0;

        List<long> fibonacciNumbers = await this.CalculateFibonacciAsync(
            task.ComputationalRange.Start,
            task.ComputationalRange.End,
            delayPerNumber,
            context,
            cancellationToken);

        this.LogAggregation(context, task, fibonacciNumbers);
        await this.CompleteAggregationAsync(context, task, cancellationToken);
    }

    private async Task<PipelineTask?> DequeueWithRetryAsync(WorkerContext context, CancellationToken cancellationToken)
    {
        return await context.RetryPipeline.ExecuteAsync(
            async ct => await context.Orchestrator.DequeueTaskAsync(context.StageId),
            cancellationToken);
    }

    private void LogAggregation(WorkerContext context, PipelineTask task, List<long> fibonacciNumbers)
    {
        context.Logger.LogInformation(
            "Worker {WorkerId} collected task {TaskId} - Primes: {PrimeCount}, Fibonacci calculated: {FibCount}",
            context.WorkerId,
            task.TaskId,
            task.Result?.PrimeCount ?? 0,
            fibonacciNumbers.Count);
    }

    private async Task CompleteAggregationAsync(
        WorkerContext context,
        PipelineTask task,
        CancellationToken cancellationToken)
    {
        context.WorkerInfo.TasksCompletedCount++;
        context.MetricsCollector?.RecordThroughput(context.StageId, 1);

        bool writeSuccess = await context.Orchestrator.WriteToOutputQueueAsync(
            task,
            context.StageId,
            context.Config.Queue.QueueWriteTimeoutMs,
            cancellationToken);

        if (!writeSuccess && context.HealthMonitor != null)
        {
            context.Logger.LogWarning(
                "Worker {WorkerId} blocked on queue write - marking DEGRADED",
                context.WorkerId);
            await context.HealthMonitor.UpdateHealthStatusAsync(
                context.WorkerId,
                HealthState.Degraded,
                CircuitBreakerState.HalfOpen);
        }
    }

    private async Task<List<long>> CalculateFibonacciAsync(
        int start, 
        int end, 
        int delayPerNumber,
        WorkerContext context,
        CancellationToken cancellationToken)
    {
        List<long> fibonacciNumbers = new();
        
        for (int n = Math.Max(0, start); n <= Math.Min(end, 30); n++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            
            long fib = this.CalculateFibonacci(n);
            fibonacciNumbers.Add(fib);
            
            if (delayPerNumber > 0)
            {
                await Task.Delay(delayPerNumber, cancellationToken);
            }
        }
        
        return fibonacciNumbers;
    }

    private long CalculateFibonacci(int n)
    {
        if (n <= 1) return n;
        
        long prev = 0, curr = 1;
        for (int i = 2; i <= n; i++)
        {
            long next = prev + curr;
            prev = curr;
            curr = next;
        }
        return curr;
    }
}
