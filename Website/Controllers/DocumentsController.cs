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
public class DocumentsController : Controller
{
    private static readonly string[] AllowedExtensions = [".pdf", ".docx", ".xlsx", ".pptx", ".txt"];
    private static readonly string[] PreviewableExtensions = [".pdf", ".txt", ".png", ".jpg", ".jpeg", ".gif", ".webp"];

    private readonly ApplicationDbContext _dbContext;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IFileStorageService _fileStorageService;
    private readonly IActivityLogService _activityLogService;
    private readonly IDocumentConversionService _documentConversionService;
    private readonly PortalSettings _settings;

    public DocumentsController(
        ApplicationDbContext dbContext,
        UserManager<ApplicationUser> userManager,
        IFileStorageService fileStorageService,
        IActivityLogService activityLogService,
        IDocumentConversionService documentConversionService,
        IOptions<PortalSettings> settings)
    {
        _dbContext = dbContext;
        _userManager = userManager;
        _fileStorageService = fileStorageService;
        _activityLogService = activityLogService;
        _documentConversionService = documentConversionService;
        _settings = settings.Value;
    }

    public async Task<IActionResult> Index(int? projectId, string? q)
    {
        var query = _dbContext.Documents.Include(d => d.Project).AsNoTracking().AsQueryable();

        if (projectId.HasValue)
        {
            query = query.Where(d => d.ProjectId == projectId.Value);
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            query = query.Where(d => d.Title.Contains(q) || d.OriginalFileName.Contains(q));
        }

        ViewBag.Projects = await _dbContext.Projects.Where(p => !p.IsArchived).OrderBy(p => p.Name).ToListAsync();
        ViewBag.ProjectId = projectId;
        ViewBag.Query = q;

        return View(await query.OrderByDescending(d => d.UploadedAtUtc).ToListAsync());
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
        var saved = await _fileStorageService.SaveAsync(file!, "documents", AllowedExtensions, maxBytes, cancellationToken);

        var userId = _userManager.GetUserId(User) ?? string.Empty;
        var entity = new Document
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

        _dbContext.Documents.Add(entity);
        await _dbContext.SaveChangesAsync(cancellationToken);

        await _activityLogService.LogAsync("DocumentUploaded", nameof(Document), entity.Id.ToString(), $"Document '{entity.Title}' uploaded");
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Download(int id)
    {
        var doc = await _dbContext.Documents.FindAsync(id);
        if (doc is null)
        {
            return NotFound();
        }

        var fullPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", doc.RelativePath.Replace('/', Path.DirectorySeparatorChar));
        if (!System.IO.File.Exists(fullPath))
        {
            return NotFound();
        }

        await _activityLogService.LogAsync("DocumentDownloaded", nameof(Document), doc.Id.ToString(), $"Document '{doc.Title}' downloaded");
        return PhysicalFile(fullPath, doc.ContentType, doc.OriginalFileName);
    }

    public async Task<IActionResult> View(int id)
    {
        var doc = await _dbContext.Documents.FindAsync(id);
        if (doc is null)
        {
            return NotFound();
        }

        var fullPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", doc.RelativePath.Replace('/', Path.DirectorySeparatorChar));
        if (!System.IO.File.Exists(fullPath))
        {
            return NotFound();
        }

        var extension = Path.GetExtension(doc.OriginalFileName).ToLowerInvariant();
        if (extension is ".doc" or ".docx")
        {
            var previewsRoot = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads", "previews");
            Directory.CreateDirectory(previewsRoot);

            var sourceFilePath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", doc.RelativePath.Replace('/', Path.DirectorySeparatorChar));
            var outputPdfPath = Path.Combine(previewsRoot, $"{doc.Id}.pdf");

            var converted = await _documentConversionService.TryConvertToPdfAsync(sourceFilePath, outputPdfPath);
            if (converted && System.IO.File.Exists(outputPdfPath))
            {
                await _activityLogService.LogAsync("DocumentViewed", nameof(Document), doc.Id.ToString(), $"Document '{doc.Title}' viewed as converted PDF");
                Response.Headers["Content-Disposition"] = $"inline; filename=\"{Path.GetFileNameWithoutExtension(doc.OriginalFileName)}.pdf\"";
                return PhysicalFile(outputPdfPath, "application/pdf");
            }
        }

        if (!PreviewableExtensions.Contains(extension))
        {
            ViewBag.FileName = doc.OriginalFileName;
            ViewBag.ControllerName = "Documents";
            ViewBag.DownloadId = doc.Id;
            return View("~/Views/Shared/PreviewNotAvailable.cshtml");
        }

        await _activityLogService.LogAsync("DocumentViewed", nameof(Document), doc.Id.ToString(), $"Document '{doc.Title}' viewed");
        Response.Headers["Content-Disposition"] = $"inline; filename=\"{doc.OriginalFileName}\"";
        return PhysicalFile(fullPath, doc.ContentType);
    }

    [Authorize(Roles = "SuperAdmin,Admin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var doc = await _dbContext.Documents.FindAsync(id);
        if (doc is null)
        {
            return NotFound();
        }

        await _fileStorageService.DeleteIfExistsAsync(doc.RelativePath);
        _dbContext.Documents.Remove(doc);
        await _dbContext.SaveChangesAsync();

        await _activityLogService.LogAsync("DocumentDeleted", nameof(Document), doc.Id.ToString(), $"Document '{doc.Title}' deleted");
        return RedirectToAction(nameof(Index));
    }
}
