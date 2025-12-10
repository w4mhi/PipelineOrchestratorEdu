using System.Collections.Generic;

namespace PipelineOrchestrator.Models;

/// <summary>
/// Represents the result of task processing.
/// </summary>
public class TaskResult
{
    /// <summary>
    /// Gets or sets the count of prime numbers found.
    /// </summary>
    public int PrimeCount { get; set; }
    
    /// <summary>
    /// Gets or sets the list of prime numbers found.
    /// </summary>
    public List<int> Primes { get; set; } = new();
}
