using System.Security.Claims;
using Website.Data;
using Website.Models;
using Website.Services.Interfaces;

namespace Website.Services;

public class ActivityLogService : IActivityLogService
{
    private readonly ApplicationDbContext _dbContext;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public ActivityLogService(ApplicationDbContext dbContext, IHttpContextAccessor httpContextAccessor)
    {
        _dbContext = dbContext;
        _httpContextAccessor = httpContextAccessor;
    }

    public async Task LogAsync(string action, string entityType, string entityId, string details = "")
    {
        var httpContext = _httpContextAccessor.HttpContext;
        var userId = httpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrWhiteSpace(userId))
        {
            return;
        }

        var ip = httpContext?.Connection.RemoteIpAddress?.ToString() ?? string.Empty;

        _dbContext.ActivityLogs.Add(new ActivityLog
        {
            UserId = userId,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            Details = details,
            IpAddress = ip,
            OccurredAtUtc = DateTime.UtcNow
        });

        await _dbContext.SaveChangesAsync();
    }
}
