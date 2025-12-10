using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using PipelineOrchestrator.Models;
using PipelineOrchestrator.Services;

namespace PipelineOrchestrator.Controllers;

/// <summary>
/// Controller for managing pipeline lifecycle operations.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class PipelineController : ControllerBase
{
    private readonly IPipelineOrchestrator orchestrator;
    private readonly ILogger<PipelineController> logger;

    public PipelineController(
        IPipelineOrchestrator orchestrator,
        ILogger<PipelineController> logger)
    {
        this.orchestrator = orchestrator;
        this.logger = logger;
    }

    /// <summary>
    /// Gets the current operational state of the pipeline.
    /// </summary>
    [HttpGet("state")]
    public ActionResult<PipelineState> GetState()
    {
        PipelineState state = this.orchestrator.GetPipelineState();
        return Ok(state);
    }

    /// <summary>
    /// Pre-demo health check endpoint to verify the pipeline is ready.
    /// Returns system status and worker counts for demo readiness validation.
    /// </summary>
    [HttpGet("ready")]
    public async Task<IActionResult> GetReadiness()
    {
        PipelineState currentState = this.orchestrator.GetPipelineState();
        System.Collections.Generic.IEnumerable<WorkerInfo> workers = await this.orchestrator.GetWorkersAsync();
        int totalWorkers = System.Linq.Enumerable.Count(workers);
        int healthyWorkers = System.Linq.Enumerable.Count(workers, w => w.HealthStatus.State == HealthState.Healthy);
        
        var readinessResponse = new
        {
            ready = currentState == PipelineState.Running && totalWorkers > 0,
            pipelineState = currentState.ToString(),
            totalWorkers,
            healthyWorkers,
            unhealthyWorkers = totalWorkers - healthyWorkers,
            message = currentState == PipelineState.Running && totalWorkers > 0
                ? "Pipeline is ready for demo"
                : currentState != PipelineState.Running
                    ? $"Pipeline is not running (state: {currentState})"
                    : "No workers registered - wait for startup to complete"
        };
        
        if (readinessResponse.ready)
        {
            return Ok(readinessResponse);
        }
        
        return StatusCode(503, readinessResponse);
    }

    /// <summary>
    /// Resets the pipeline for a clean demo restart.
    /// Performs shutdown and restart in one operation.
    /// </summary>
    [HttpPost("reset")]
    public async Task<IActionResult> Reset()
    {
        this.logger.LogInformation("Demo reset request received");
        
        PipelineState currentState = this.orchestrator.GetPipelineState();
        
        // If already stopped, just restart
        if (currentState == PipelineState.Stopped)
        {
            await this.orchestrator.RestartPipelineAsync();
            return Ok(new { message = "Pipeline restarted from stopped state" });
        }
        
        // If running, do full shutdown then restart
        if (currentState == PipelineState.Running)
        {
            await this.orchestrator.ShutdownPipelineAsync(this.HttpContext.RequestAborted);
            await this.orchestrator.RestartPipelineAsync();
            return Ok(new { message = "Pipeline reset complete - shutdown and restart performed" });
        }
        
        // If shutting down, wait and then restart
        if (currentState == PipelineState.ShuttingDown)
        {
            return BadRequest(new { message = "Pipeline is currently shutting down - please wait and try again" });
        }
        
        return BadRequest(new { message = $"Unknown pipeline state: {currentState}" });
    }

    /// <summary>
    /// Initiates a graceful shutdown of the pipeline.
    /// </summary>
    [HttpPost("shutdown")]
    public async Task<IActionResult> Shutdown()
    {
        this.logger.LogInformation("Shutdown request received");
        
        PipelineState currentState = this.orchestrator.GetPipelineState();
        if (currentState != PipelineState.Running)
        {
            return BadRequest(new { message = $"Cannot shutdown pipeline - current state: {currentState}" });
        }

        await this.orchestrator.ShutdownPipelineAsync(this.HttpContext.RequestAborted);
        return Ok(new { message = "Pipeline shutdown initiated" });
    }

    /// <summary>
    /// Restarts the pipeline after it has been stopped.
    /// Note: This requires a full application restart as workers are managed by the hosting infrastructure.
    /// </summary>
    [HttpPost("restart")]
    public IActionResult Restart()
    {
        this.logger.LogInformation("Restart request received");
        
        PipelineState currentState = this.orchestrator.GetPipelineState();
        if (currentState != PipelineState.Stopped)
        {
            return BadRequest(new { message = $"Cannot restart pipeline - current state: {currentState}" });
        }

        // Note: In the current architecture, workers are managed by IHostedService lifecycle
        // A full restart requires restarting the application
        return Ok(new { message = "Pipeline restart requires application restart. Please stop and restart the application." });
    }
}
