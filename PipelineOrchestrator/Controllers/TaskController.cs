using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PipelineOrchestrator.Models;
using PipelineOrchestrator.Services;
using TaskStatus = PipelineOrchestrator.Models.TaskStatus;

namespace PipelineOrchestrator.Controllers;

/// <summary>
/// REST API controller for manual task injection and pipeline management.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class TaskController : ControllerBase
{
    private readonly PipelineConfig config;
    private readonly IPipelineOrchestrator orchestrator;
    private readonly ILogger<TaskController> logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="TaskController"/> class.
    /// </summary>
    /// <param name="config">The pipeline configuration.</param>
    /// <param name="orchestrator">The pipeline orchestrator service.</param>
    /// <param name="logger">The logger instance.</param>
    public TaskController(
        IOptions<PipelineConfig> config,
        IPipelineOrchestrator orchestrator,
        ILogger<TaskController> logger)
    {
        this.config = config.Value;
        this.orchestrator = orchestrator;
        this.logger = logger;
    }

    /// <summary>
    /// Creates and enqueues a new task with specified priority and computational range.
    /// </summary>
    /// <param name="request">The task creation request.</param>
    /// <returns>The created task details.</returns>
    [HttpPost]
    [ProducesResponseType(typeof(PipelineTask), 200)]
    [ProducesResponseType(503)]
    public async Task<IActionResult> CreateTask([FromBody] CreateTaskRequest request)
    {
        // Validate input
        if (request.ComputationalRange.Start < 1 || request.ComputationalRange.End < request.ComputationalRange.Start)
        {
            return this.BadRequest("Invalid computational range");
        }

        // Check backpressure
        int queueDepth = await this.orchestrator.GetStage2QueueDepthAsync();
        if (queueDepth > this.config.Queue.BackpressureThreshold)
        {
            this.logger.LogWarning("Rejecting task due to backpressure - queue depth: {QueueDepth}", queueDepth);
            return this.StatusCode(503, "System under high load - backpressure active");
        }

        // Create task
        PipelineTask task = new PipelineTask
        {
            Priority = request.Priority,
            ComputationalRange = request.ComputationalRange,
            CreatedAt = DateTime.UtcNow,
            Status = TaskStatus.Pending
        };

        // Enqueue to Stage 2
        await this.orchestrator.EnqueueTaskAsync(task, StageId.Stage2);

        this.logger.LogInformation("Manually created task {TaskId} with priority {Priority}", 
            task.TaskId, task.Priority);

        return this.Ok(task);
    }

    /// <summary>
    /// Health check endpoint for system status.
    /// </summary>
    /// <returns>System health status.</returns>
    [HttpGet("health")]
    public async Task<IActionResult> GetHealth()
    {
        PipelineStage? stage2 = await this.orchestrator.GetStageAsync(StageId.Stage2);
        
        return this.Ok(new
        {
            Status = "Healthy",
            Timestamp = DateTime.UtcNow,
            HealthyWorkers = stage2?.HealthyWorkerCount ?? 0,
            TotalWorkers = stage2?.WorkerCount ?? 0,
            QueueDepth = stage2?.InputQueueDepth ?? 0
        });
    }
}
