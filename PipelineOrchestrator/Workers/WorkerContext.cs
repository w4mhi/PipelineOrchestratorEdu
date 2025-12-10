using Microsoft.Extensions.Logging;
using PipelineOrchestrator.Models;
using PipelineOrchestrator.Services;
using Polly;

namespace PipelineOrchestrator.Workers;

/// <summary>
/// Context passed to worker actions containing all necessary dependencies and state.
/// </summary>
public class WorkerContext
{
    public required string WorkerId { get; init; }
    public required StageId StageId { get; init; }
    public required WorkerCapability Capability { get; init; }
    public required WorkerInfo WorkerInfo { get; set; }
    public required IPipelineOrchestrator Orchestrator { get; init; }
    public required IHealthMonitor? HealthMonitor { get; init; }
    public required IMetricsCollector? MetricsCollector { get; init; }
    public required PipelineConfig Config { get; init; }
    public required ILogger Logger { get; init; }
    public required System.Random Random { get; init; }
    public required ResiliencePipeline RetryPipeline { get; init; }
    public required int MinDelayMs { get; init; }
    public required int MaxDelayMs { get; init; }
}
