using Website.Models.ViewModels;

namespace Website.Services.Interfaces;

public interface IDashboardService
{
    Task<DashboardStatsViewModel> GetStatsAsync(CancellationToken cancellationToken = default);
}
