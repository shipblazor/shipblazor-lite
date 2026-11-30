using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace SaaSStarter.Web.Data;

public class ApplicationUser : IdentityUser
{
    [MaxLength(100)]
    public string? DisplayName { get; set; }

    /// <summary>The organization the user is currently working in (remembered across sessions).</summary>
    public Guid? CurrentOrganizationId { get; set; }

    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

    /// <summary>Hides the getting-started checklist on the Overview page.</summary>
    public bool OnboardingDismissed { get; set; }
}
