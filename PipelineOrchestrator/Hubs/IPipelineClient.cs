using System.Threading.Tasks;
using PipelineOrchestrator.Models;

namespace PipelineOrchestrator.Hubs;

/// <summary>
/// Defines client-side methods that can be invoked from the server via SignalR.
/// </summary>
public interface IPipelineClient
{
    /// <summary>
    /// Receives a pipeline state snapshot from the server.
    /// </summary>
    /// <param name="snapshot">The current pipeline state snapshot.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    Task ReceivePipelineState(PipelineStateSnapshot snapshot);
}
