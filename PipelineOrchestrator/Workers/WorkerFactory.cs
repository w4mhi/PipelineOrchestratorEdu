using System;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PipelineOrchestrator.Models;
using PipelineOrchestrator.Services;

namespace PipelineOrchestrator.Workers;

/// <summary>
/// Factory for creating generic workers with specific actions.
/// Supports scalable, action-based worker architecture.
/// </summary>
public static class WorkerFactory
{
    /// <summary>
    /// Creates a worker with a specific action based on stage configuration.
    /// </summary>
    public static IHostedService CreateWorker(
        StageId stageId,
        string workerId,
        WorkerCapability capability,
        int minDelayMs,
        int maxDelayMs,
        IPipelineOrchestrator orchestrator,
        IHealthMonitor? healthMonitor,
        IMetricsCollector? metricsCollector,
        PipelineConfig config,
        string actionName,
        ILogger logger)
    {
        // Select action based on ActionName from configuration
        IWorkerAction action = actionName switch
        {
            WorkerActionNames.Generator => new GenerateTaskAction(),
            WorkerActionNames.Prime => new ProcessTaskAction(),
            WorkerActionNames.Fibonacci => new AggregateResultsAction(),
            _ => throw new InvalidOperationException(
                $"Unknown ActionName: {actionName}. Valid values are: " +
                $"'{WorkerActionNames.Generator}', '{WorkerActionNames.Prime}', " +
                $"'{WorkerActionNames.Fibonacci}'.")
        };

        return new GenericWorker(
            stageId,
            workerId,
            capability,
            minDelayMs,
            maxDelayMs,
            orchestrator,
            healthMonitor,
            metricsCollector,
            config,
            action,
            logger);
    }

    /// <summary>
    /// Creates a worker with a custom action - enables adding new stages dynamically.
    /// </summary>
    public static IHostedService CreateWorkerWithAction(
        StageId stageId,
        string workerId,
        WorkerCapability capability,
        int minDelayMs,
        int maxDelayMs,
        IPipelineOrchestrator orchestrator,
        IHealthMonitor? healthMonitor,
        IMetricsCollector? metricsCollector,
        PipelineConfig config,
        IWorkerAction action,
        ILogger logger)
    {
        return new GenericWorker(
            stageId,
            workerId,
            capability,
            minDelayMs,
            maxDelayMs,
            orchestrator,
            healthMonitor,
            metricsCollector,
            config,
            action,
            logger);
    }
}
