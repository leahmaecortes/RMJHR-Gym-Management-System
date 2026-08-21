using System.Security.Claims;
using RMJHR_Gym_Management_System.Models;

namespace RMJHR_Gym_Management_System.Services;

public static class StaffDisplayName
{
    public const string AdminDisplayRole = AppRoles.Admin;
    public const string StaffDisplayRole = "Payments & Membership Staff";
    public const string EmployeeRole = AppRoles.LegacyEmployee;

    private static readonly string[] AdminAliases =
    [
        "admin",
        "rmjhr",
        "rmjhr",
        "rmjhr admin",
        "rmjhr admin",
        "leahmaecortes10",
        "leah mae cortes",
        "admin@rmjhrgym.com",
        "admin@rmjhrgym.com"
    ];

    public static string FromClaims(ClaimsPrincipal? user, string fallback = "User")
    {
        if (user?.Identity?.IsAuthenticated != true) return fallback;

        var role = user.FindFirst(ClaimTypes.Role)?.Value;
        if (!string.IsNullOrWhiteSpace(role)) return RoleLabel(role);

        return ForAuditValue(user.Identity?.Name, null, fallback);
    }

    public static string AccountNameFromClaims(ClaimsPrincipal? user, string fallback = "User")
    {
        if (user?.Identity?.IsAuthenticated != true) return fallback;
        var name = user.FindFirst(ClaimTypes.GivenName)?.Value;
        if (!string.IsNullOrWhiteSpace(name)) return name.Trim();

        return user.Identity?.Name?.Trim() ?? fallback;
    }

    public static string RoleLabel(string? role)
        => AppRoles.Label(role);

    public static bool IsStaffRole(ClaimsPrincipal? user) =>
        user?.Identity?.IsAuthenticated == true &&
        !AppPermissions.IsAdmin(user);

    public static string NormalizeStoredRole(string? role) =>
        AppRoles.NormalizeStoredRole(role);

    public static bool IsAllowedStoredRole(string? role) => AppRoles.IsAllowedStoredRole(role);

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
            return RoleLabel(matchedUser.Role);
        }

        if (AppRoles.IsAllowedStoredRole(display))
        {
            return RoleLabel(display);
        }

        return IsKnownAdminAlias(display) ? AdminDisplayRole : StaffDisplayRole;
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
