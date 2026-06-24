namespace Website.Services.Interfaces;

public interface IActivityLogService
{
    Task LogAsync(string action, string entityType, string entityId, string details = "");
}
