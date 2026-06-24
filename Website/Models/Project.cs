using System.ComponentModel.DataAnnotations;
using Website.Models.Identity;

namespace Website.Models;

public class Project
{
    public int Id { get; set; }

    [Required, MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [Required, MaxLength(100)]
    public string Code { get; set; } = string.Empty;

    [MaxLength(2000)]
    public string Description { get; set; } = string.Empty;

    [MaxLength(1500)]
    public string Objective { get; set; } = string.Empty;

    [MaxLength(1500)]
    public string Scope { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string TechnologiesUsed { get; set; } = string.Empty;

    [MaxLength(500)]
    public string ArchitectureDiagramPath { get; set; } = string.Empty;

    [Required, MaxLength(50)]
    public string Status { get; set; } = "Active";

    public DateTime? StartDate { get; set; }
    public DateTime? EndDate { get; set; }

    [MaxLength(1000)]
    public string TeamMembers { get; set; } = string.Empty;

    [MaxLength(200)]
    public string ProjectOwnerName { get; set; } = string.Empty;

    [MaxLength(500)]
    public string Tags { get; set; } = string.Empty;

    public bool IsArchived { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAtUtc { get; set; }

    public string? OwnerUserId { get; set; }
    public ApplicationUser? OwnerUser { get; set; }

    public ICollection<Document> Documents { get; set; } = new List<Document>();
    public ICollection<Video> Videos { get; set; } = new List<Video>();
    public ICollection<ScriptFile> Scripts { get; set; } = new List<ScriptFile>();
    public ICollection<ProjectLink> ProjectLinks { get; set; } = new List<ProjectLink>();
}
