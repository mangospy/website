using System.ComponentModel.DataAnnotations;

namespace Website.Models.ViewModels;

public class ProjectLinkCreateViewModel
{
    [Required]
    public int ProjectId { get; set; }

    [Required, MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    [Required, MaxLength(1000)]
    [Url]
    public string Url { get; set; } = string.Empty;

    [MaxLength(4000)]
    public string Description { get; set; } = string.Empty;
}
