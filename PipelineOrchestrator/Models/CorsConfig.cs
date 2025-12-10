using System.Collections.Generic;

namespace PipelineOrchestrator.Models;

/// <summary>
/// CORS configuration.
/// </summary>
public class CorsConfig
{
    public List<string> AllowedOrigins { get; set; } = new() { "http://localhost:5000" };
}
