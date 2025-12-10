using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PipelineOrchestrator.Hubs;
using PipelineOrchestrator.Models;

namespace PipelineOrchestrator.Services;

/// <summary>
/// Background service that periodically broadcasts pipeline state updates to connected SignalR clients.
/// </summary>
public class BroadcastService : BackgroundService
{
    private readonly PipelineConfig config;
    private readonly IHubContext<PipelineHub, IPipelineClient> hubContext;
    private readonly IMetricsCollector metricsCollector;
    private readonly ILogger<BroadcastService> logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="BroadcastService"/> class.
    /// </summary>
    /// <param name="config">The pipeline configuration.</param>
    /// <param name="hubContext">The SignalR hub context for broadcasting.</param>
    /// <param name="metricsCollector">The metrics collector service.</param>
    /// <param name="logger">The logger instance.</param>
    public BroadcastService(
        IOptions<PipelineConfig> config,
        IHubContext<PipelineHub, IPipelineClient> hubContext,
        IMetricsCollector metricsCollector,
        ILogger<BroadcastService> logger)
    {
        this.config = config.Value;
        this.hubContext = hubContext;
        this.metricsCollector = metricsCollector;
        this.logger = logger;
    }

    /// <summary>
    /// Executes the broadcast service, periodically collecting and broadcasting pipeline state.
    /// </summary>
    /// <param name="stoppingToken">Token to signal cancellation.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        this.logger.LogInformation("Broadcast Service started");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                PipelineStateSnapshot state = await this.metricsCollector.CollectCurrentStateAsync();
                await this.hubContext.Clients.All.ReceivePipelineState(state);
                
                this.logger.LogDebug("Broadcast pipeline state to all clients");
                
                // Always use configured interval - broadcast continues during shutdown
                await Task.Delay(this.config.Monitoring.SignalRBroadcastIntervalMs, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                // Normal shutdown, exit gracefully
                break;
            }
            catch (Exception ex)
            {
                this.logger.LogError(ex, "Error broadcasting pipeline state");
                try
                {
                    await Task.Delay(this.config.General.ErrorDelayMs, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }

        this.logger.LogInformation("Broadcast Service stopped");
    }
}
