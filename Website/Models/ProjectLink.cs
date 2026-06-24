using System.ComponentModel.DataAnnotations;
using Website.Models.Identity;

namespace Website.Models;

public class ProjectLink
{
    public int Id { get; set; }

    [Required]
    public int ProjectId { get; set; }

    [Required, MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    [Required, MaxLength(1000)]
    [Url]
    public string Url { get; set; } = string.Empty;

    [MaxLength(4000)]
    public string Description { get; set; } = string.Empty;

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public string AddedByUserId { get; set; } = string.Empty;
    public ApplicationUser? AddedByUser { get; set; }
    public Project? Project { get; set; }
}
