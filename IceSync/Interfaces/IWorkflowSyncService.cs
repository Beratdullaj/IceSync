namespace IceSync.Interfaces
{
    public interface IWorkflowSyncService
    {
        Task SyncNowAsync(CancellationToken ct = default);
    }
}
