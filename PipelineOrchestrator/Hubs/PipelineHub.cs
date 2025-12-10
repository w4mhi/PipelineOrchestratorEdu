using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using PipelineOrchestrator.Models;
using PipelineOrchestrator.Services;

namespace PipelineOrchestrator.Hubs;

/// <summary>
/// SignalR hub for real-time pipeline state broadcasting to connected web clients.
/// </summary>
public class PipelineHub : Hub<IPipelineClient>
{
    private readonly IMetricsCollector metricsCollector;
    private readonly ILogger<PipelineHub> logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="PipelineHub"/> class.
    /// </summary>
    /// <param name="metricsCollector">The metrics collector service.</param>
    /// <param name="logger">The logger instance.</param>
    public PipelineHub(
        IMetricsCollector metricsCollector,
        ILogger<PipelineHub> logger)
    {
        this.metricsCollector = metricsCollector;
        this.logger = logger;
    }

    /// <summary>
    /// Called when a client connects to the hub. Sends the current pipeline state to the new client.
    /// </summary>
    /// <returns>A task representing the asynchronous operation.</returns>
    public override async Task OnConnectedAsync()
    {
        this.logger.LogInformation("Client connected: {ConnectionId}", this.Context.ConnectionId);
        
        // Send initial state
        PipelineStateSnapshot state = await this.metricsCollector.CollectCurrentStateAsync();
        await this.Clients.Caller.ReceivePipelineState(state);
        
        await base.OnConnectedAsync();
    }

    /// <summary>
    /// Called when a client disconnects from the hub.
    /// </summary>
    /// <param name="exception">The exception that caused the disconnection, if any.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public override Task OnDisconnectedAsync(Exception? exception)
    {
        this.logger.LogInformation("Client disconnected: {ConnectionId}", Context.ConnectionId);
        return base.OnDisconnectedAsync(exception);
    }

    /// <summary>
    /// Retrieves the current pipeline state on demand.
    /// </summary>
    /// <returns>The current pipeline state snapshot.</returns>
    public async Task<PipelineStateSnapshot> GetCurrentState()
    {
        return await this.metricsCollector.CollectCurrentStateAsync();
    }
}
