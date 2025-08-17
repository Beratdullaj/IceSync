using IceSync.Data;
using IceSync.Interfaces;
using IceSync.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace IceSync.Controllers;

public class WorkflowsController : Controller
{
    private readonly AppDbContext _db;
    private readonly IUniversalLoaderClient _client;
    private readonly ILogger<WorkflowsController> _log;

    public WorkflowsController(AppDbContext db, IUniversalLoaderClient client, ILogger<WorkflowsController> log)
    {
        _db = db;
        _client = client;
        _log = log;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var data = await _db.Workflows
            .AsNoTracking()
            .OrderByDescending(x => x.WorkflowId)
            .ToListAsync(ct);

        return View("Index", data);
    }

    [HttpPost("/workflows/{id:int}/run")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Run(int id,bool waitOutput, bool decodeOutput, CancellationToken ct)
    {
        try
        {
            var ok = await _client.RunWorkflowAsync(id, waitOutput, decodeOutput, ct);
            TempData["Flash"] = ok ? "Workflow started successfully." : "Failed to start workflow.";
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Run workflow failed for {Id}", id);
            TempData["Flash"] = "Failed to start workflow.";
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("/workflows")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Preview(CancellationToken ct)
    {
        try
        {
            _log.LogInformation("Fetching latest workflows from API...");

            var latest = await _client.GetWorkflowsAsync(ct);

            if (latest is null || latest.Count == 0)
            {
                _log.LogWarning("API returned no workflows.");
                TempData["Flash"] = "No workflows found from API.";
                return RedirectToAction(nameof(Index));
            }

            var mapped = latest.Select(a => new Workflow
            {
                WorkflowId = a.Id,
                WorkflowName = a.Name,
                IsActive = a.IsActive,
                MultiExecBehavior = a.MultiExecBehavior
            }).ToList();

            _log.LogInformation("Mapped {Count} workflows to view model.", mapped.Count);

            TempData["IsLivePreview"] = true;
            ViewBag.IsLivePreview = true;

            return View("Index", mapped);
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Error while loading workflows.");
            TempData["Flash"] = $"Error loading workflows: {ex.Message}";
            return RedirectToAction(nameof(Index));
        }
    }
}
