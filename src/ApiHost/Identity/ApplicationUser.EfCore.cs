using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace ApiHost.Identity;

// A row in Identity's AspNetUsers table (Data/EfCore/AppDbContext.cs). Roles, external logins
// and passkeys are in Identity's own tables.
public class ApplicationUser : IdentityUser
{
    // Optional name shown in the app instead of the email address.
    [MaxLength(100)]
    public string? DisplayName { get; set; }

    // The uploaded profile picture's key in file storage (Pictures/PictureFiles.cs), if any.
    [MaxLength(200)]
    public string? PictureKey { get; set; }

    // The cookie choices (Analytics/AnalyticsOptions.cs) they last made while signed in, so the
    // banner doesn't ask again on another device; null until then (Features/Account/ConsentEndpoint.cs).
    public int? ConsentVersion { get; set; }

    public bool ConsentAnalytics { get; set; }

    public bool ConsentMarketing { get; set; }

    public DateTimeOffset? ConsentGivenAt { get; set; }
}
