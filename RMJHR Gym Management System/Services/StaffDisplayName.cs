using System.Security.Claims;
using RMJHR_Gym_Management_System.Models;

namespace RMJHR_Gym_Management_System.Services;

public static class StaffDisplayName
{
    public const string AdminDisplayRole = "Admin";
    public const string StaffDisplayRole = "Staff";
    public const string EmployeeRole = "Employee";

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
        if (user.IsInRole(AdminDisplayRole)) return AdminDisplayRole;
        if (user.IsInRole(EmployeeRole) || user.IsInRole(StaffDisplayRole)) return StaffDisplayRole;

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
    {
        var display = role?.Trim();
        if (string.IsNullOrWhiteSpace(display)) return StaffDisplayRole;
        return display.Equals(AdminDisplayRole, StringComparison.OrdinalIgnoreCase)
            ? AdminDisplayRole
            : StaffDisplayRole;
    }

    public static bool IsStaffRole(ClaimsPrincipal? user) =>
        user?.Identity?.IsAuthenticated == true &&
        (user.IsInRole(EmployeeRole) || user.IsInRole(StaffDisplayRole));

    public static string NormalizeStoredRole(string? role) =>
        string.Equals(role?.Trim(), AdminDisplayRole, StringComparison.OrdinalIgnoreCase)
            ? AdminDisplayRole
            : EmployeeRole;

    public static bool IsAllowedStoredRole(string? role)
    {
        var normalized = role?.Trim();
        return !string.IsNullOrWhiteSpace(normalized) &&
            (normalized.Equals(AdminDisplayRole, StringComparison.OrdinalIgnoreCase) ||
             normalized.Equals(EmployeeRole, StringComparison.OrdinalIgnoreCase) ||
             normalized.Equals(StaffDisplayRole, StringComparison.OrdinalIgnoreCase));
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
            return RoleLabel(matchedUser.Role);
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
