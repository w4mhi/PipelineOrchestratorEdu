using System;

namespace PipelineOrchestrator.Models;

/// <summary>
/// Configuration for a single pipeline stage.
/// </summary>
public class StageConfig
{
    /// <summary>
    /// Gets or sets the stage number (1-10).
    /// </summary>
    public int StageNumber { get; set; }
    
    /// <summary>
    /// Gets or sets the display name for this stage.
    /// </summary>
    public string StageName { get; set; } = string.Empty;
    
    /// <summary>
    /// Gets or sets the action name that determines what this stage does.
    /// Valid values: "Generator", "Prime", "Fibonacci"
    /// </summary>
    public string ActionName { get; set; } = string.Empty;
    
    /// <summary>
    /// Gets or sets the number of fast workers for this stage.
    /// </summary>
    public int FastWorkerCount { get; set; } = 1;
    
    /// <summary>
    /// Gets or sets the number of slow workers for this stage.
    /// </summary>
    public int SlowWorkerCount { get; set; } = 0;
    
    /// <summary>
    /// Gets or sets the minimum delay in milliseconds for slow workers.
    /// </summary>
    public int SlowWorkerMinDelayMs { get; set; } = 50;
    
    /// <summary>
    /// Gets or sets the maximum delay in milliseconds for slow workers.
    /// </summary>
    public int SlowWorkerMaxDelayMs { get; set; } = 200;
    
    /// <summary>
    /// Gets or sets the fast worker delay in milliseconds (for stages with fixed delays).
    /// </summary>
    public int FastWorkerDelayMs { get; set; } = 50;
    
    /// <summary>
    /// Gets or sets the output queue capacity for this stage.
    /// </summary>
    public int OutputQueueCapacity { get; set; } = 20;
    
    /// <summary>
    /// Gets or sets the task generation minimum delay for Stage 1 generator.
    /// </summary>
    public int TaskGenerationMinDelayMs { get; set; } = 500;
    
    /// <summary>
    /// Gets or sets the task generation maximum delay for Stage 1 generator.
    /// </summary>
    public int TaskGenerationMaxDelayMs { get; set; } = 2000;
    
    /// <summary>
    /// Gets the total number of workers for this stage.
    /// </summary>
    public int TotalWorkerCount => this.FastWorkerCount + this.SlowWorkerCount;
    
    /// <summary>
    /// Determines the stage type based on ActionName.
    /// </summary>
    public StageType GetStageType()
    {
        return this.ActionName switch
        {
            WorkerActionNames.Generator => StageType.Generator,
            WorkerActionNames.Prime => StageType.Prime,
            WorkerActionNames.Fibonacci => StageType.Fibonacci,
            _ => throw new InvalidOperationException($"Unknown ActionName: {this.ActionName}")
        };
    }
}
