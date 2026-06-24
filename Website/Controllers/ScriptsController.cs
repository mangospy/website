using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Website.Data;
using Website.Models;
using Website.Models.Configuration;
using Website.Models.Identity;
using Website.Services.Interfaces;

namespace Website.Controllers;

[Authorize]
public class ScriptsController : Controller
{
    private static readonly string[] AllowedExtensions = [".txt", ".pdf", ".docx"];
    private static readonly string[] PreviewableExtensions = [".pdf", ".txt"];

    private readonly ApplicationDbContext _dbContext;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IFileStorageService _fileStorageService;
    private readonly IActivityLogService _activityLogService;
    private readonly PortalSettings _settings;

    public ScriptsController(
        ApplicationDbContext dbContext,
        UserManager<ApplicationUser> userManager,
        IFileStorageService fileStorageService,
        IActivityLogService activityLogService,
        IOptions<PortalSettings> settings)
    {
        _dbContext = dbContext;
        _userManager = userManager;
        _fileStorageService = fileStorageService;
        _activityLogService = activityLogService;
        _settings = settings.Value;
    }

    public async Task<IActionResult> Index(int? projectId, string? q)
    {
        var query = _dbContext.Scripts.Include(s => s.Project).AsNoTracking().AsQueryable();

        if (projectId.HasValue)
        {
            query = query.Where(s => s.ProjectId == projectId.Value);
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            query = query.Where(s => s.Title.Contains(q) || s.OriginalFileName.Contains(q));
        }

        ViewBag.Projects = await _dbContext.Projects.Where(p => !p.IsArchived).OrderBy(p => p.Name).ToListAsync();
        ViewBag.ProjectId = projectId;
        ViewBag.Query = q;

        return View(await query.OrderByDescending(s => s.UploadedAtUtc).ToListAsync());
    }

    [Authorize(Roles = "SuperAdmin,Admin")]
    public async Task<IActionResult> Upload(int? projectId)
    {
        ViewBag.Projects = await _dbContext.Projects.Where(p => !p.IsArchived).OrderBy(p => p.Name).ToListAsync();
        ViewBag.ProjectId = projectId;
        return View();
    }

    [Authorize(Roles = "SuperAdmin,Admin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestFormLimits(MultipartBodyLengthLimit = 524_288_000)]
    [RequestSizeLimit(524_288_000)]
    public async Task<IActionResult> Upload(int projectId, string title, IFormFile file, CancellationToken cancellationToken)
    {
        if (file is null || string.IsNullOrWhiteSpace(title))
        {
            ModelState.AddModelError(string.Empty, "Project, title and file are required.");
        }

        var project = await _dbContext.Projects.FindAsync(projectId);
        if (project is null)
        {
            ModelState.AddModelError(string.Empty, "Project not found.");
        }

        if (!ModelState.IsValid)
        {
            ViewBag.Projects = await _dbContext.Projects.Where(p => !p.IsArchived).OrderBy(p => p.Name).ToListAsync();
            ViewBag.ProjectId = projectId;
            return View();
        }

        var maxBytes = _settings.MaxFileSizeMb * 1024L * 1024L;
        var saved = await _fileStorageService.SaveAsync(file!, "scripts", AllowedExtensions, maxBytes, cancellationToken);

        var userId = _userManager.GetUserId(User) ?? string.Empty;
        var entity = new ScriptFile
        {
            ProjectId = projectId,
            Title = title,
            OriginalFileName = file!.FileName,
            StoredFileName = saved.StoredFileName,
            RelativePath = saved.RelativePath,
            FileSizeBytes = saved.FileSizeBytes,
            ContentType = saved.ContentType,
            UploadedByUserId = userId,
            UploadedAtUtc = DateTime.UtcNow
        };

        _dbContext.Scripts.Add(entity);
        await _dbContext.SaveChangesAsync(cancellationToken);

        await _activityLogService.LogAsync("ScriptUploaded", nameof(ScriptFile), entity.Id.ToString(), $"Script '{entity.Title}' uploaded");
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Download(int id)
    {
        var script = await _dbContext.Scripts.FindAsync(id);
        if (script is null)
        {
            return NotFound();
        }

        var fullPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", script.RelativePath.Replace('/', Path.DirectorySeparatorChar));
        if (!System.IO.File.Exists(fullPath))
        {
            return NotFound();
        }

        await _activityLogService.LogAsync("ScriptDownloaded", nameof(ScriptFile), script.Id.ToString(), $"Script '{script.Title}' downloaded");
        return PhysicalFile(fullPath, script.ContentType, script.OriginalFileName);
    }

    public async Task<IActionResult> View(int id)
    {
        var script = await _dbContext.Scripts.FindAsync(id);
        if (script is null)
        {
            return NotFound();
        }

        var fullPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", script.RelativePath.Replace('/', Path.DirectorySeparatorChar));
        if (!System.IO.File.Exists(fullPath))
        {
            return NotFound();
        }

        var extension = Path.GetExtension(script.OriginalFileName).ToLowerInvariant();
        if (!PreviewableExtensions.Contains(extension))
        {
            ViewBag.FileName = script.OriginalFileName;
            ViewBag.ControllerName = "Scripts";
            ViewBag.DownloadId = script.Id;
            return View("~/Views/Shared/PreviewNotAvailable.cshtml");
        }

        await _activityLogService.LogAsync("ScriptViewed", nameof(ScriptFile), script.Id.ToString(), $"Script '{script.Title}' viewed");
        Response.Headers["Content-Disposition"] = $"inline; filename=\"{script.OriginalFileName}\"";
        return PhysicalFile(fullPath, script.ContentType);
    }

    [Authorize(Roles = "SuperAdmin,Admin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var script = await _dbContext.Scripts.FindAsync(id);
        if (script is null)
        {
            return NotFound();
        }

        await _fileStorageService.DeleteIfExistsAsync(script.RelativePath);
        _dbContext.Scripts.Remove(script);
        await _dbContext.SaveChangesAsync();

        await _activityLogService.LogAsync("ScriptDeleted", nameof(ScriptFile), script.Id.ToString(), $"Script '{script.Title}' deleted");
        return RedirectToAction(nameof(Index));
    }
}
