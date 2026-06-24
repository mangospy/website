using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Website.Data;

namespace Website.Controllers;

[Authorize(Roles = "SuperAdmin")]
public class ActivityLogsController : Controller
{
    private readonly ApplicationDbContext _dbContext;

    public ActivityLogsController(ApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IActionResult> Index(string? q)
    {
        var query = _dbContext.ActivityLogs.Include(a => a.User).AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(q))
        {
            query = query.Where(a => a.Action.Contains(q) || a.EntityType.Contains(q) || a.Details.Contains(q));
        }

        ViewBag.Query = q;
        var items = await query.OrderByDescending(a => a.OccurredAtUtc).Take(500).ToListAsync();
        return View(items);
    }
}
