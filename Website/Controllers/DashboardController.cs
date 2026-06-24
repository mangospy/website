using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Website.Services.Interfaces;

namespace Website.Controllers;

[Authorize]
public class DashboardController : Controller
{
    private readonly IDashboardService _dashboardService;

    public DashboardController(IDashboardService dashboardService)
    {
        _dashboardService = dashboardService;
    }

    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var vm = await _dashboardService.GetStatsAsync(cancellationToken);
        return View(vm);
    }

    [Authorize(Roles = "SuperAdmin")]
    public async Task<IActionResult> Database(CancellationToken cancellationToken)
    {
        var vm = await _dashboardService.GetStatsAsync(cancellationToken);
        return View(vm);
    }

    [Authorize(Roles = "SuperAdmin,Admin")]
    public IActionResult UploadCenter(int? projectId)
    {
        ViewBag.ProjectId = projectId;
        return View();
    }
}
