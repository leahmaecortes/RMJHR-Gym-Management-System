using System.Security.Claims;
using RJHMR_Gym_Management_System.Models;

namespace RJHMR_Gym_Management_System.Services;

public static class StaffDisplayName
{
    private static readonly string[] AdminAliases =
    [
        "admin",
        "rmjhr",
        "rjhmr",
        "rmjhr admin",
        "rjhmr admin",
        "leahmaecortes10",
        "leah mae cortes",
        "admin@rmjhrgym.com",
        "admin@rjhmrgym.com"
    ];

    public static string FromClaims(ClaimsPrincipal? user, string fallback = "User")
    {
        if (user?.Identity?.IsAuthenticated != true) return fallback;
        if (user.IsInRole("Admin")) return "Admin";

        var name = user.FindFirst(ClaimTypes.GivenName)?.Value;
        if (!string.IsNullOrWhiteSpace(name)) return name.Trim();

        return ForAuditValue(user.Identity?.Name, null, fallback);
    }

    public static string ForAuditValue(string? value, IEnumerable<User>? users = null, string fallback = "System")
    {
        var display = value?.Trim();
        if (string.IsNullOrWhiteSpace(display)) return fallback;
        if (display.Equals("System", StringComparison.OrdinalIgnoreCase)) return "System";

        var matchedUser = users?.FirstOrDefault(user =>
            Matches(display, user.Username) ||
            Matches(display, user.Email) ||
            Matches(display, user.FullName));

        if (matchedUser is not null)
        {
            return matchedUser.Role.Equals("Admin", StringComparison.OrdinalIgnoreCase)
                ? "Admin"
                : string.IsNullOrWhiteSpace(matchedUser.FullName) ? matchedUser.Username : matchedUser.FullName.Trim();
        }

        return IsKnownAdminAlias(display) ? "Admin" : display;
    }

    public static string ForInventoryAuditValue(string? value, IEnumerable<User>? users = null)
    {
        var display = value?.Trim();
        if (string.IsNullOrWhiteSpace(display)) return "Admin";
        if (display.Equals("System", StringComparison.OrdinalIgnoreCase)) return "Admin";

        return ForAuditValue(display, users);
    }

    public static bool IsKnownAdminAlias(string? value)
    {
        var normalized = value?.Trim();
        return !string.IsNullOrWhiteSpace(normalized) &&
            AdminAliases.Any(alias => alias.Equals(normalized, StringComparison.OrdinalIgnoreCase));
    }

    private static bool Matches(string value, string? candidate) =>
        !string.IsNullOrWhiteSpace(candidate) &&
        value.Equals(candidate.Trim(), StringComparison.OrdinalIgnoreCase);
}
