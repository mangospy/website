using System.ComponentModel.DataAnnotations;
using Website.Models.Identity;

namespace Website.Models;

public abstract class BaseFileResource
{
    public int Id { get; set; }

    [Required]
    public int ProjectId { get; set; }

    [Required, MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    [Required, MaxLength(255)]
    public string OriginalFileName { get; set; } = string.Empty;

    [Required, MaxLength(255)]
    public string StoredFileName { get; set; } = string.Empty;

    [Required, MaxLength(500)]
    public string RelativePath { get; set; } = string.Empty;

    public long FileSizeBytes { get; set; }

    [Required, MaxLength(100)]
    public string ContentType { get; set; } = string.Empty;

    public DateTime UploadedAtUtc { get; set; } = DateTime.UtcNow;

    [Required]
    public string UploadedByUserId { get; set; } = string.Empty;

    public ApplicationUser? UploadedByUser { get; set; }
    public Project? Project { get; set; }
}
