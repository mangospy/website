namespace Website.Models.ViewModels;

public class DashboardStatsViewModel
{
    public int TotalProjects { get; set; }
    public int TotalDocuments { get; set; }
    public int TotalVideos { get; set; }
    public int TotalScripts { get; set; }
    public int TotalUsers { get; set; }

    public List<RecentUploadItemViewModel> RecentUploads { get; set; } = new();
    public List<ActivityLog> RecentActivities { get; set; } = new();
}

public class RecentUploadItemViewModel
{
    public string Type { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string ProjectName { get; set; } = string.Empty;
    public DateTime UploadedAtUtc { get; set; }
}
