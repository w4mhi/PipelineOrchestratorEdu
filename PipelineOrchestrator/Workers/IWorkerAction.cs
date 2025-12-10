using System.Threading;
using System.Threading.Tasks;

namespace PipelineOrchestrator.Workers;

/// <summary>
/// Base interface for all worker actions.
/// </summary>
public interface IWorkerAction
{
    Task ExecuteAsync(
        WorkerContext context,
        CancellationToken cancellationToken);
}
