using Microsoft.AspNetCore.Identity;

namespace Website.Models.Identity;

public class ApplicationUser : IdentityUser
{
    public string FullName { get; set; } = string.Empty;
    public bool IsLockedManually { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
