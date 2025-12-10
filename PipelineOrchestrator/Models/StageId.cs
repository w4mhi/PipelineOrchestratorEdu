namespace PipelineOrchestrator.Models;

/// <summary>
/// Identifies the stages of the pipeline processing workflow (up to 10 stages).
/// </summary>
public enum StageId
{
    /// <summary>
    /// Stage 1: Always the Generator - generates tasks and enqueues them for processing.
    /// </summary>
    Stage1 = 1,
    
    /// <summary>
    /// Stage 2: Even stage - calculates Fibonacci numbers.
    /// </summary>
    Stage2 = 2,
    
    /// <summary>
    /// Stage 3: Odd stage - calculates prime numbers.
    /// </summary>
    Stage3 = 3,
    
    /// <summary>
    /// Stage 4: Even stage - calculates Fibonacci numbers.
    /// </summary>
    Stage4 = 4,
    
    /// <summary>
    /// Stage 5: Odd stage - calculates prime numbers.
    /// </summary>
    Stage5 = 5,
    
    /// <summary>
    /// Stage 6: Even stage - calculates Fibonacci numbers.
    /// </summary>
    Stage6 = 6,
    
    /// <summary>
    /// Stage 7: Odd stage - calculates prime numbers.
    /// </summary>
    Stage7 = 7,
    
    /// <summary>
    /// Stage 8: Even stage - calculates Fibonacci numbers.
    /// </summary>
    Stage8 = 8,
    
    /// <summary>
    /// Stage 9: Odd stage - calculates prime numbers.
    /// </summary>
    Stage9 = 9,
    
    /// <summary>
    /// Stage 10: Even stage - calculates Fibonacci numbers.
    /// </summary>
    Stage10 = 10
}
