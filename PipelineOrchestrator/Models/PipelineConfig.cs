using System;
using System.Collections.Generic;
using System.Linq;

namespace PipelineOrchestrator.Models;

/// <summary>
/// Configuration settings for the pipeline orchestrator system.
/// </summary>
public class PipelineConfig
{
    /// <summary>
    /// Gets or sets the list of stage configurations (minimum 2, maximum 10).
    /// </summary>
    public List<StageConfig> Stages { get; set; } = new();
    
    /// <summary>
    /// Gets or sets queue management configuration.
    /// </summary>
    public QueueConfig Queue { get; set; } = new();
    
    /// <summary>
    /// Gets or sets health monitoring configuration.
    /// </summary>
    public HealthConfig Health { get; set; } = new();
    
    /// <summary>
    /// Gets or sets task configuration.
    /// </summary>
    public TaskConfig Tasks { get; set; } = new();
    
    /// <summary>
    /// Gets or sets monitoring and metrics configuration.
    /// </summary>
    public MonitoringConfig Monitoring { get; set; } = new();
    
    /// <summary>
    /// Gets or sets general system configuration.
    /// </summary>
    public GeneralConfig General { get; set; } = new();
    
    /// <summary>
    /// Validates the configuration and throws an exception if invalid.
    /// </summary>
    public void Validate()
    {
        if (this.Stages == null || this.Stages.Count < 2)
        {
            throw new InvalidOperationException(
                "Pipeline requires at least 2 stages. " +
                "Please configure at least 2 stages in appsettings.json.");
        }
        
        if (this.Stages.Count > 10)
        {
            throw new InvalidOperationException(
                $"Pipeline supports a maximum of 10 stages. " +
                $"You have configured {this.Stages.Count} stages. " +
                "Please reduce the number of stages in appsettings.json.");
        }
        
        this.ValidateStageConfigurations();
    }

    private void ValidateStageConfigurations()
    {
        for (int i = 0; i < this.Stages.Count; i++)
        {
            this.ValidateStageNumber(i);
            this.ValidateActionName(i);
            this.ValidateWorkerCounts(i);
        }
    }

    private void ValidateStageNumber(int index)
    {
        if (this.Stages[index].StageNumber != index + 1)
        {
            throw new InvalidOperationException(
                $"Stage numbers must be sequential starting from 1. " +
                $"Expected stage {index + 1}, but found stage {this.Stages[index].StageNumber}.");
        }
    }

    private void ValidateActionName(int index)
    {
        string? actionName = this.Stages[index].ActionName?.Trim();
        if (string.IsNullOrEmpty(actionName))
        {
            throw new InvalidOperationException(
                $"Stage {this.Stages[index].StageNumber} ({this.Stages[index].StageName}): " +
                "ActionName is required. Valid values are: " +
                $"'{WorkerActionNames.Generator}', '{WorkerActionNames.Prime}', " +
                $"'{WorkerActionNames.Fibonacci}'.");
        }
        
        if (actionName != WorkerActionNames.Generator && 
            actionName != WorkerActionNames.Prime && 
            actionName != WorkerActionNames.Fibonacci)
        {
            throw new InvalidOperationException(
                $"Stage {this.Stages[index].StageNumber} ({this.Stages[index].StageName}): " +
                $"Invalid ActionName '{actionName}'. Valid values are: " +
                $"'{WorkerActionNames.Generator}', '{WorkerActionNames.Prime}', " +
                $"'{WorkerActionNames.Fibonacci}'.");
        }
        
        if (this.Stages[index].StageNumber == 1 && actionName != WorkerActionNames.Generator)
        {
            throw new InvalidOperationException(
                $"Stage 1 must have ActionName '{WorkerActionNames.Generator}', but found '{actionName}'.");
        }
    }

    private void ValidateWorkerCounts(int index)
    {
        int totalWorkers = this.Stages[index].FastWorkerCount + this.Stages[index].SlowWorkerCount;
        if (totalWorkers > 10)
        {
            throw new InvalidOperationException(
                $"Stage {this.Stages[index].StageNumber} ({this.Stages[index].StageName}): " +
                $"Total worker count (Fast + Slow = {this.Stages[index].FastWorkerCount} + " +
                $"{this.Stages[index].SlowWorkerCount} = {totalWorkers}) exceeds maximum of 10 workers per stage.");
        }
        
        if (totalWorkers < 1)
        {
            throw new InvalidOperationException(
                $"Stage {this.Stages[index].StageNumber} ({this.Stages[index].StageName}): " +
                "At least 1 worker (Fast or Slow) is required.");
        }
    }
    
    /// <summary>
    /// Gets a stage configuration by stage number.
    /// </summary>
    public StageConfig? GetStage(int stageNumber)
    {
        return this.Stages.FirstOrDefault(s => s.StageNumber == stageNumber);
    }
}
