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
public class VideosController : Controller
{
    private static readonly string[] AllowedExtensions = [".mp4"];

    private readonly ApplicationDbContext _dbContext;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IFileStorageService _fileStorageService;
    private readonly IActivityLogService _activityLogService;
    private readonly IWebHostEnvironment _environment;
    private readonly PortalSettings _settings;

    public VideosController(
        ApplicationDbContext dbContext,
        UserManager<ApplicationUser> userManager,
        IFileStorageService fileStorageService,
        IActivityLogService activityLogService,
        IWebHostEnvironment environment,
        IOptions<PortalSettings> settings)
    {
        _dbContext = dbContext;
        _userManager = userManager;
        _fileStorageService = fileStorageService;
        _activityLogService = activityLogService;
        _environment = environment;
        _settings = settings.Value;
    }

    public async Task<IActionResult> Index(int? projectId, string? q)
    {
        var query = _dbContext.Videos.Include(v => v.Project).AsNoTracking().AsQueryable();

        if (projectId.HasValue)
        {
            query = query.Where(v => v.ProjectId == projectId.Value);
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            query = query.Where(v => v.Title.Contains(q) || v.OriginalFileName.Contains(q));
        }

        ViewBag.Projects = await _dbContext.Projects.Where(p => !p.IsArchived).OrderBy(p => p.Name).ToListAsync();
        ViewBag.ProjectId = projectId;
        ViewBag.Query = q;

        return View(await query.OrderByDescending(v => v.UploadedAtUtc).ToListAsync());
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
    [RequestFormLimits(MultipartBodyLengthLimit = 2_147_483_647)]
    [RequestSizeLimit(2_147_483_647)]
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
        var saved = await _fileStorageService.SaveAsync(file!, "videos", AllowedExtensions, maxBytes, cancellationToken);

        var userId = _userManager.GetUserId(User) ?? string.Empty;
        var entity = new Video
        {
            ProjectId = projectId,
            Title = title,
            OriginalFileName = file!.FileName,
            StoredFileName = saved.StoredFileName,
            RelativePath = saved.RelativePath,
            FileSizeBytes = saved.FileSizeBytes,
            ContentType = string.IsNullOrWhiteSpace(saved.ContentType) ? "video/mp4" : saved.ContentType,
            UploadedByUserId = userId,
            UploadedAtUtc = DateTime.UtcNow
        };

        _dbContext.Videos.Add(entity);
        await _dbContext.SaveChangesAsync(cancellationToken);

        await _activityLogService.LogAsync("VideoUploaded", nameof(Video), entity.Id.ToString(), $"Video '{entity.Title}' uploaded");
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "SuperAdmin,Admin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestFormLimits(MultipartBodyLengthLimit = 2_147_483_647)]
    [RequestSizeLimit(2_147_483_647)]
    public async Task<IActionResult> UploadChunk(
        int projectId,
        string uploadId,
        int chunkIndex,
        int totalChunks,
        IFormFile chunk,
        CancellationToken cancellationToken)
    {
        if (chunk is null || chunk.Length == 0)
        {
            return BadRequest("Chunk is missing.");
        }

        if (string.IsNullOrWhiteSpace(uploadId) || totalChunks <= 0 || chunkIndex < 0)
        {
            return BadRequest("Invalid chunk metadata.");
        }

        var projectExists = await _dbContext.Projects.AnyAsync(p => p.Id == projectId && !p.IsArchived, cancellationToken);
        if (!projectExists)
        {
            return BadRequest("Project not found.");
        }

        var chunkRoot = Path.Combine(_environment.WebRootPath, "uploads", "videos", "chunks", uploadId);
        Directory.CreateDirectory(chunkRoot);

        var chunkPath = Path.Combine(chunkRoot, $"{chunkIndex:D8}.part");
        await using var stream = new FileStream(chunkPath, FileMode.Create, FileAccess.Write, FileShare.None);
        await chunk.CopyToAsync(stream, cancellationToken);

        return Json(new { success = true, uploadedChunk = chunkIndex + 1, totalChunks });
    }

    [Authorize(Roles = "SuperAdmin,Admin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CompleteChunkUpload(
        int projectId,
        string title,
        string uploadId,
        string originalFileName,
        string? contentType,
        int totalChunks,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(uploadId) || string.IsNullOrWhiteSpace(originalFileName))
        {
            return BadRequest("Missing required fields.");
        }

        var extension = Path.GetExtension(originalFileName).ToLowerInvariant();
        if (!AllowedExtensions.Contains(extension))
        {
            return BadRequest("Only MP4 files are allowed.");
        }

        var project = await _dbContext.Projects.FindAsync([projectId], cancellationToken);
        if (project is null)
        {
            return BadRequest("Project not found.");
        }

        var chunkRoot = Path.Combine(_environment.WebRootPath, "uploads", "videos", "chunks", uploadId);
        if (!Directory.Exists(chunkRoot))
        {
            return BadRequest("Upload session not found.");
        }

        var chunkFiles = Directory.GetFiles(chunkRoot, "*.part").OrderBy(x => x).ToList();
        if (chunkFiles.Count != totalChunks)
        {
            return BadRequest("Not all chunks uploaded yet.");
        }

        var maxBytes = _settings.MaxFileSizeMb * 1024L * 1024L;
        var uploadRoot = Path.Combine(_environment.WebRootPath, "uploads", "videos");
        Directory.CreateDirectory(uploadRoot);

        var storedFileName = $"{Guid.NewGuid():N}{extension}";
        var finalPath = Path.Combine(uploadRoot, storedFileName);

        long totalSize = 0;
        await using (var output = new FileStream(finalPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            foreach (var part in chunkFiles)
            {
                var partInfo = new FileInfo(part);
                totalSize += partInfo.Length;
                if (totalSize > maxBytes)
                {
                    output.Close();
                    System.IO.File.Delete(finalPath);
                    Directory.Delete(chunkRoot, true);
                    return BadRequest($"File exceeds max size of {_settings.MaxFileSizeMb} MB.");
                }

                await using var input = new FileStream(part, FileMode.Open, FileAccess.Read, FileShare.Read);
                await input.CopyToAsync(output, cancellationToken);
            }
        }

        Directory.Delete(chunkRoot, true);

        var userId = _userManager.GetUserId(User) ?? string.Empty;
        var entity = new Video
        {
            ProjectId = projectId,
            Title = title,
            OriginalFileName = originalFileName,
            StoredFileName = storedFileName,
            RelativePath = Path.Combine("uploads", "videos", storedFileName).Replace("\\", "/"),
            FileSizeBytes = totalSize,
            ContentType = string.IsNullOrWhiteSpace(contentType) ? "video/mp4" : contentType,
            UploadedByUserId = userId,
            UploadedAtUtc = DateTime.UtcNow
        };

        _dbContext.Videos.Add(entity);
        await _dbContext.SaveChangesAsync(cancellationToken);
        await _activityLogService.LogAsync("VideoUploaded", nameof(Video), entity.Id.ToString(), $"Video '{entity.Title}' uploaded via chunked upload");

        return Json(new { success = true, redirectUrl = Url.Action(nameof(Index), new { projectId }) });
    }

    public async Task<IActionResult> Stream(int id)
    {
        var video = await _dbContext.Videos.FindAsync(id);
        if (video is null)
        {
            return NotFound();
        }

        var fullPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", video.RelativePath.Replace('/', Path.DirectorySeparatorChar));
        if (!System.IO.File.Exists(fullPath))
        {
            return NotFound();
        }

        return PhysicalFile(fullPath, video.ContentType, enableRangeProcessing: true);
    }

    public async Task<IActionResult> Download(int id)
    {
        var video = await _dbContext.Videos.FindAsync(id);
        if (video is null)
        {
            return NotFound();
        }

        var fullPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", video.RelativePath.Replace('/', Path.DirectorySeparatorChar));
        if (!System.IO.File.Exists(fullPath))
        {
            return NotFound();
        }

        await _activityLogService.LogAsync("VideoDownloaded", nameof(Video), video.Id.ToString(), $"Video '{video.Title}' downloaded");
        return PhysicalFile(fullPath, video.ContentType, video.OriginalFileName, enableRangeProcessing: true);
    }

    [Authorize(Roles = "SuperAdmin,Admin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var video = await _dbContext.Videos.FindAsync(id);
        if (video is null)
        {
            return NotFound();
        }

        await _fileStorageService.DeleteIfExistsAsync(video.RelativePath);
        _dbContext.Videos.Remove(video);
        await _dbContext.SaveChangesAsync();

        await _activityLogService.LogAsync("VideoDeleted", nameof(Video), video.Id.ToString(), $"Video '{video.Title}' deleted");
        return RedirectToAction(nameof(Index));
    }
}
