using System;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PipelineOrchestrator.Models;
using PipelineOrchestrator.Services;
using Polly;
using Polly.Retry;

namespace PipelineOrchestrator.Workers;

/// <summary>
/// Generic worker implementation that executes pluggable actions.
/// This design allows for scalable pipeline stages without code duplication.
/// </summary>
public class GenericWorker : BackgroundService
{
    private readonly StageId stageId;
    private readonly string workerId;
    private readonly WorkerCapability capability;
    private readonly int minDelayMs;
    private readonly int maxDelayMs;
    private readonly IPipelineOrchestrator orchestrator;
    private readonly IHealthMonitor? healthMonitor;
    private readonly IMetricsCollector? metricsCollector;
    private readonly PipelineConfig config;
    private readonly ILogger logger;
    private readonly IWorkerAction action;
    private readonly Random random = new();
    private readonly ResiliencePipeline retryPipeline;
    private WorkerInfo? workerInfo;

    public GenericWorker(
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
        this.stageId = stageId;
        this.workerId = workerId;
        this.capability = capability;
        this.minDelayMs = minDelayMs;
        this.maxDelayMs = maxDelayMs;
        this.orchestrator = orchestrator;
        this.healthMonitor = healthMonitor;
        this.metricsCollector = metricsCollector;
        this.config = config;
        this.logger = logger;
        this.action = action;
        
        this.retryPipeline = this.BuildRetryPipeline();
    }

    /// <summary>
    /// Builds the Polly retry pipeline with exponential backoff configuration.
    /// </summary>
    private ResiliencePipeline BuildRetryPipeline()
    {
        return new ResiliencePipelineBuilder()
            .AddRetry(new RetryStrategyOptions
            {
                MaxRetryAttempts = int.MaxValue,
                Delay = TimeSpan.FromMilliseconds(this.config.General.RetryMinDelayMs),
                BackoffType = DelayBackoffType.Exponential,
                MaxDelay = TimeSpan.FromMilliseconds(this.config.General.RetryMaxDelayMs),
                UseJitter = true,
                ShouldHandle = new PredicateBuilder().Handle<Exception>(),
                OnRetry = this.OnRetryCallback
            })
            .Build();
    }

    /// <summary>
    /// Callback for retry events - logs retry attempts periodically.
    /// </summary>
    private ValueTask OnRetryCallback(OnRetryArguments<object> args)
    {
        if (args.AttemptNumber == 0 || args.AttemptNumber % 10 == 0)
        {
            this.logger.LogDebug(
                "Worker {WorkerId} retry attempt {Attempt}, delay: {Delay}ms",
                this.workerId,
                args.AttemptNumber + 1,
                args.RetryDelay.TotalMilliseconds);
        }
        return ValueTask.CompletedTask;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await this.RegisterWorkerAsync();

        this.logger.LogInformation(
            "{StageId} Worker {WorkerId} ({Capability}) started with delay {MinMs}-{MaxMs}ms",
            this.stageId,
            this.workerId,
            this.capability,
            this.minDelayMs,
            this.maxDelayMs);

        await this.RunWorkerLoopAsync(stoppingToken);
        
        this.logger.LogInformation("{StageId} Worker {WorkerId} stopped", this.stageId, this.workerId);
    }

    /// <summary>
    /// Registers the worker with the orchestrator at startup.
    /// </summary>
    private async Task RegisterWorkerAsync()
    {
        this.workerInfo = new WorkerInfo
        {
            WorkerId = this.workerId,
            StageId = this.stageId,
            CapabilityLevel = this.capability
        };
        await this.orchestrator.RegisterWorkerAsync(this.workerInfo);
    }

    /// <summary>
    /// Main worker loop that processes tasks until shutdown.
    /// </summary>
    private async Task RunWorkerLoopAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                WorkerContext context = this.CreateWorkerContext();
                await this.action.ExecuteAsync(context, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                this.logger.LogInformation(
                    "{StageId} Worker {WorkerId} stopping - application shutdown",
                    this.stageId,
                    this.workerId);
                break;
            }
            catch (ChannelClosedException)
            {
                await this.HandleChannelClosedAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                await this.HandleWorkerErrorAsync(ex, stoppingToken);
            }
        }
    }

    /// <summary>
    /// Creates the worker context for action execution.
    /// </summary>
    private WorkerContext CreateWorkerContext()
    {
        return new WorkerContext
        {
            WorkerId = this.workerId,
            StageId = this.stageId,
            Capability = this.capability,
            WorkerInfo = this.workerInfo!,
            Orchestrator = this.orchestrator,
            HealthMonitor = this.healthMonitor,
            MetricsCollector = this.metricsCollector,
            Config = this.config,
            Logger = this.logger,
            Random = this.random,
            RetryPipeline = this.retryPipeline,
            MinDelayMs = this.minDelayMs,
            MaxDelayMs = this.maxDelayMs
        };
    }

    /// <summary>
    /// Handles channel closed exceptions during shutdown.
    /// </summary>
    private async Task HandleChannelClosedAsync(CancellationToken stoppingToken)
    {
        this.logger.LogDebug(
            "{StageId} Worker {WorkerId} detected channel closure - waiting",
            this.stageId,
            this.workerId);
        await Task.Delay(this.config.General.ErrorDelayMs, stoppingToken);
    }

    /// <summary>
    /// Handles unexpected errors in the worker loop.
    /// </summary>
    private async Task HandleWorkerErrorAsync(Exception ex, CancellationToken stoppingToken)
    {
        this.logger.LogError(ex, "Error in {StageId} Worker {WorkerId}", this.stageId, this.workerId);
        await Task.Delay(this.config.General.ErrorDelayMs * 5, stoppingToken);
    }
}
