using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Website.Data;
using Website.Models;
using Website.Models.Identity;
using Website.Services.Interfaces;

namespace Website.Controllers;

[Authorize]
public class ProjectsController : Controller
{
    private readonly ApplicationDbContext _dbContext;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IActivityLogService _activityLogService;

    public ProjectsController(ApplicationDbContext dbContext, UserManager<ApplicationUser> userManager, IActivityLogService activityLogService)
    {
        _dbContext = dbContext;
        _userManager = userManager;
        _activityLogService = activityLogService;
    }

    public async Task<IActionResult> Index(string? q, string? status, bool archived = false)
    {
        var query = _dbContext.Projects.AsNoTracking().AsQueryable();

        query = query.Where(p => p.IsArchived == archived);

        if (!string.IsNullOrWhiteSpace(q))
        {
            query = query.Where(p => p.Name.Contains(q) || p.Code.Contains(q) || p.Tags.Contains(q));
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            query = query.Where(p => p.Status == status);
        }

        ViewBag.Query = q;
        ViewBag.Status = status;
        ViewBag.Archived = archived;

        return View(await query.OrderByDescending(p => p.CreatedAtUtc).ToListAsync());
    }

    public async Task<IActionResult> Details(int id)
    {
        var project = await _dbContext.Projects
            .Include(p => p.Documents)
            .Include(p => p.Videos)
            .Include(p => p.Scripts)
            .Include(p => p.ProjectLinks)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (project is null)
        {
            return NotFound();
        }

        return View(project);
    }

    [Authorize(Roles = "SuperAdmin,Admin")]
    public IActionResult Create()
    {
        return View(new Project());
    }

    [Authorize(Roles = "SuperAdmin,Admin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Project project)
    {
        if (!ModelState.IsValid)
        {
            return View(project);
        }

        project.CreatedAtUtc = DateTime.UtcNow;
        project.OwnerUserId = _userManager.GetUserId(User);

        _dbContext.Projects.Add(project);
        await _dbContext.SaveChangesAsync();

        await _activityLogService.LogAsync("ProjectCreated", nameof(Project), project.Id.ToString(), $"Project '{project.Name}' created");
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "SuperAdmin,Admin")]
    public async Task<IActionResult> Edit(int id)
    {
        var project = await _dbContext.Projects.FindAsync(id);
        if (project is null)
        {
            return NotFound();
        }

        return View(project);
    }

    [Authorize(Roles = "SuperAdmin,Admin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, Project input)
    {
        var project = await _dbContext.Projects.FindAsync(id);
        if (project is null)
        {
            return NotFound();
        }

        if (!ModelState.IsValid)
        {
            return View(input);
        }

        project.Name = input.Name;
        project.Code = input.Code;
        project.Description = input.Description;
        project.Objective = input.Objective;
        project.Scope = input.Scope;
        project.TechnologiesUsed = input.TechnologiesUsed;
        project.ArchitectureDiagramPath = input.ArchitectureDiagramPath;
        project.Status = input.Status;
        project.StartDate = input.StartDate;
        project.EndDate = input.EndDate;
        project.TeamMembers = input.TeamMembers;
        project.ProjectOwnerName = input.ProjectOwnerName;
        project.Tags = input.Tags;
        project.UpdatedAtUtc = DateTime.UtcNow;

        await _dbContext.SaveChangesAsync();

        await _activityLogService.LogAsync("ProjectUpdated", nameof(Project), project.Id.ToString(), $"Project '{project.Name}' updated");
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "SuperAdmin,Admin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Archive(int id)
    {
        var project = await _dbContext.Projects.FindAsync(id);
        if (project is null)
        {
            return NotFound();
        }

        project.IsArchived = true;
        project.UpdatedAtUtc = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync();

        await _activityLogService.LogAsync("ProjectArchived", nameof(Project), project.Id.ToString(), $"Project '{project.Name}' archived");
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "SuperAdmin,Admin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var project = await _dbContext.Projects.FindAsync(id);
        if (project is null)
        {
            return NotFound();
        }

        _dbContext.Projects.Remove(project);
        await _dbContext.SaveChangesAsync();

        await _activityLogService.LogAsync("ProjectDeleted", nameof(Project), id.ToString(), $"Project '{project.Name}' deleted");
        return RedirectToAction(nameof(Index));
    }
}
