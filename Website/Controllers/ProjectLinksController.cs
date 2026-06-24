using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Website.Data;
using Website.Models;
using Website.Models.Identity;
using Website.Models.ViewModels;
using Website.Services.Interfaces;

namespace Website.Controllers;

[Authorize]
public class ProjectLinksController : Controller
{
    private readonly ApplicationDbContext _dbContext;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IActivityLogService _activityLogService;

    public ProjectLinksController(
        ApplicationDbContext dbContext,
        UserManager<ApplicationUser> userManager,
        IActivityLogService activityLogService)
    {
        _dbContext = dbContext;
        _userManager = userManager;
        _activityLogService = activityLogService;
    }

    [Authorize(Roles = "SuperAdmin,Admin")]
    public async Task<IActionResult> Create(int? projectId)
    {
        if (!projectId.HasValue)
        {
            var firstProjectId = await _dbContext.Projects
                .Where(p => !p.IsArchived)
                .OrderBy(p => p.Name)
                .Select(p => (int?)p.Id)
                .FirstOrDefaultAsync();

            if (!firstProjectId.HasValue)
            {
                TempData["Error"] = "Create a project first, then add link resources.";
                return RedirectToAction("Index", "Projects");
            }

            return RedirectToAction(nameof(Create), new { projectId = firstProjectId.Value });
        }

        var project = await _dbContext.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.Id == projectId.Value);
        if (project is null)
        {
            return NotFound();
        }

        ViewBag.ProjectName = project.Name;
        return View(new ProjectLinkCreateViewModel { ProjectId = project.Id });
    }

    [Authorize(Roles = "SuperAdmin,Admin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ProjectLinkCreateViewModel model)
    {
        var project = await _dbContext.Projects.FindAsync(model.ProjectId);
        if (project is null)
        {
            ModelState.AddModelError(string.Empty, "Project not found.");
        }

        if (!ModelState.IsValid)
        {
            ViewBag.ProjectName = project?.Name ?? "Project";
            return View(model);
        }

        var userId = _userManager.GetUserId(User) ?? string.Empty;
        var link = new ProjectLink
        {
            ProjectId = model.ProjectId,
            Title = model.Title,
            Url = model.Url,
            Description = model.Description,
            AddedByUserId = userId,
            CreatedAtUtc = DateTime.UtcNow
        };

        _dbContext.ProjectLinks.Add(link);
        await _dbContext.SaveChangesAsync();

        await _activityLogService.LogAsync("ProjectLinkAdded", nameof(ProjectLink), link.Id.ToString(), $"Link '{link.Title}' added to project '{project!.Name}'");
        return RedirectToAction("Details", "Projects", new { id = model.ProjectId });
    }

    [Authorize(Roles = "SuperAdmin,Admin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var link = await _dbContext.ProjectLinks.Include(l => l.Project).FirstOrDefaultAsync(l => l.Id == id);
        if (link is null)
        {
            return NotFound();
        }

        var projectId = link.ProjectId;
        _dbContext.ProjectLinks.Remove(link);
        await _dbContext.SaveChangesAsync();

        await _activityLogService.LogAsync("ProjectLinkDeleted", nameof(ProjectLink), id.ToString(), $"Link '{link.Title}' deleted");
        return RedirectToAction("Details", "Projects", new { id = projectId });
    }
}
