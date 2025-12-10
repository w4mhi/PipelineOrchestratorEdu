namespace PipelineOrchestrator.Models;

/// <summary>
/// Defines the type of processing performed by a stage.
/// </summary>
public enum StageType
{
    /// <summary>
    /// Generator stage - creates tasks.
    /// </summary>
    Generator,
    
    /// <summary>
    /// Prime calculation stage.
    /// </summary>
    Prime,
    
    /// <summary>
    /// Fibonacci calculation stage.
    /// </summary>
    Fibonacci
}
