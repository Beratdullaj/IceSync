using IceSync.Dtos;

namespace IceSync.Interfaces;

public interface IUniversalLoaderClient
{
    Task<IReadOnlyList<WorkflowDto>> GetWorkflowsAsync(CancellationToken ct);
    Task<bool> RunWorkflowAsync(int workflowId, bool waitOutput, bool decodeOutput, CancellationToken ct);
}
