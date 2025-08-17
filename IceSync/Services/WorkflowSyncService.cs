using IceSync.Data;
using IceSync.Interfaces;
using IceSync.Models;
using Microsoft.EntityFrameworkCore;

namespace IceSync.Services;

public class WorkflowSyncService : BackgroundService, IWorkflowSyncService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<WorkflowSyncService> _logger;
    private static readonly TimeSpan SyncInterval = TimeSpan.FromMinutes(30);

    public WorkflowSyncService(IServiceProvider serviceProvider, ILogger<WorkflowSyncService> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await SyncNowAsync(stoppingToken);

        using var timer = new PeriodicTimer(SyncInterval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await SyncNowAsync(stoppingToken);
        }
    }

    public async Task SyncNowAsync(CancellationToken ct = default)
    {
        try
        {
            using var scope = _serviceProvider.CreateScope();
            var client = scope.ServiceProvider.GetRequiredService<IUniversalLoaderClient>();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var apiWorkflows = await client.GetWorkflowsAsync(ct);
            var dbList = await db.Workflows.AsNoTracking().ToListAsync(ct);

            var dbMap = dbList.ToDictionary(x => x.WorkflowId);
            var seen = new HashSet<int>();

            int added = 0, updated = 0;

            foreach (var apiWorkflow in apiWorkflows)
            {
                seen.Add(apiWorkflow.Id);

                var workflow = new Workflow
                {
                    WorkflowId = apiWorkflow.Id,
                    WorkflowName = apiWorkflow.Name,
                    IsActive = apiWorkflow.IsActive,
                    MultiExecBehavior = apiWorkflow.MultiExecBehavior
                };

                if (!dbMap.ContainsKey(apiWorkflow.Id))
                {
                    db.Workflows.Add(workflow);
                    added++;
                }
                else
                {
                    db.Workflows.Update(workflow);
                    updated++;
                }
            }

            var toDelete = dbList.Where(w => !seen.Contains(w.WorkflowId)).ToList();
            if (toDelete.Count > 0)
                db.Workflows.RemoveRange(toDelete);

            await db.SaveChangesAsync(ct);

            _logger.LogInformation("Workflow sync completed. Added={A}, Updated={U}, Deleted={D}",
                added, updated, toDelete.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Workflow sync failed");
        }
    }
}
