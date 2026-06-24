using Microsoft.EntityFrameworkCore;
using Website.Data;
using Website.Models.ViewModels;
using Website.Services.Interfaces;

namespace Website.Services;

public class DashboardService : IDashboardService
{
    private readonly ApplicationDbContext _dbContext;

    public DashboardService(ApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<DashboardStatsViewModel> GetStatsAsync(CancellationToken cancellationToken = default)
    {
        var documents = _dbContext.Documents.Include(d => d.Project).AsNoTracking();
        var videos = _dbContext.Videos.Include(v => v.Project).AsNoTracking();
        var scripts = _dbContext.Scripts.Include(s => s.Project).AsNoTracking();

        var recentDocs = await documents
            .OrderByDescending(d => d.UploadedAtUtc)
            .Take(5)
            .Select(d => new RecentUploadItemViewModel
            {
                Type = "Document",
                Title = d.Title,
                ProjectName = d.Project != null ? d.Project.Name : "-",
                UploadedAtUtc = d.UploadedAtUtc
            })
            .ToListAsync(cancellationToken);

        var recentVideos = await videos
            .OrderByDescending(v => v.UploadedAtUtc)
            .Take(5)
            .Select(v => new RecentUploadItemViewModel
            {
                Type = "Video",
                Title = v.Title,
                ProjectName = v.Project != null ? v.Project.Name : "-",
                UploadedAtUtc = v.UploadedAtUtc
            })
            .ToListAsync(cancellationToken);

        var recentScripts = await scripts
            .OrderByDescending(s => s.UploadedAtUtc)
            .Take(5)
            .Select(s => new RecentUploadItemViewModel
            {
                Type = "Script",
                Title = s.Title,
                ProjectName = s.Project != null ? s.Project.Name : "-",
                UploadedAtUtc = s.UploadedAtUtc
            })
            .ToListAsync(cancellationToken);

        return new DashboardStatsViewModel
        {
            TotalProjects = await _dbContext.Projects.CountAsync(cancellationToken),
            TotalDocuments = await _dbContext.Documents.CountAsync(cancellationToken),
            TotalVideos = await _dbContext.Videos.CountAsync(cancellationToken),
            TotalScripts = await _dbContext.Scripts.CountAsync(cancellationToken),
            TotalUsers = await _dbContext.Users.CountAsync(cancellationToken),
            RecentUploads = recentDocs
                .Concat(recentVideos)
                .Concat(recentScripts)
                .OrderByDescending(x => x.UploadedAtUtc)
                .Take(10)
                .ToList(),
            RecentActivities = await _dbContext.ActivityLogs
                .Include(a => a.User)
                .OrderByDescending(a => a.OccurredAtUtc)
                .Take(10)
                .AsNoTracking()
                .ToListAsync(cancellationToken)
        };
    }
}
