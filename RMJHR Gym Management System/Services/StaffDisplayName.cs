using System.Security.Claims;
using RMJHR_Gym_Management_System.Models;

namespace RMJHR_Gym_Management_System.Services;

public static class StaffDisplayName
{
    public const string AdminDisplayRole = AppRoles.Admin;
    public const string StaffDisplayRole = AppRoles.PaymentsMembershipStaffLabel;
    public const string UnknownAuditUser = "Unknown User";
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

        var name = user.FindFirst(ClaimTypes.GivenName)?.Value;
        if (!string.IsNullOrWhiteSpace(name)) return name.Trim();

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

    // Stock reports may only expose roles that are allowed to perform stock actions.
    // Legacy rows without a reliable creator link are treated as equipment/inventory
    // audit rows because they could only have been created by the stock-capable flow.
    public static string ForStockReportRole(User? user, string? legacyValue, IEnumerable<User>? users = null)
    {
        if (user is not null)
            return IsAdminRole(user.Role) ? AppRoles.AdminLabel : AppRoles.EquipmentInventoryStaffLabel;

        var value = legacyValue?.Trim();
        if (string.IsNullOrWhiteSpace(value) || value.Equals("System", StringComparison.OrdinalIgnoreCase))
            return AppRoles.AdminLabel;

        var matchedUser = users?.FirstOrDefault(candidate =>
            Matches(value, candidate.Username) ||
            Matches(value, candidate.Email) ||
            Matches(value, candidate.FullName));
        if (matchedUser is not null)
            return IsAdminRole(matchedUser.Role) ? AppRoles.AdminLabel : AppRoles.EquipmentInventoryStaffLabel;

        if (IsAdminRole(value) || IsKnownAdminAlias(value)) return AppRoles.AdminLabel;

        // Legacy stock rows were only created by the inventory-capable roles.
        return AppRoles.EquipmentInventoryStaffLabel;
    }

    private static bool IsAdminRole(string? role) =>
        AppRoles.NormalizeStoredRole(role).Equals(AppRoles.Admin, StringComparison.OrdinalIgnoreCase);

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
            return matchedUser.FullName;
        }

        if (AppRoles.IsAllowedStoredRole(display))
        {
            return RoleLabel(display);
        }

        return IsKnownAdminAlias(display) ? AdminDisplayRole : display;
    }

    public static string ForInventoryAuditValue(string? value, IEnumerable<User>? users = null)
    {
        var display = value?.Trim();
        if (string.IsNullOrWhiteSpace(display)) return "Admin";
        if (display.Equals("System", StringComparison.OrdinalIgnoreCase)) return "Admin";

        return ForAuditValue(display, users);
    }

    public static string ForEquipmentInventoryAuditValue(string? value, IEnumerable<User>? users = null, string fallback = UnknownAuditUser)
    {
        var display = value?.Trim();
        if (string.IsNullOrWhiteSpace(display)) return fallback;
        if (display.Equals("System", StringComparison.OrdinalIgnoreCase)) return "System";

        var matchedUser = users?.FirstOrDefault(user =>
            Matches(display, user.Username) ||
            Matches(display, user.Email) ||
            Matches(display, user.FullName));

        if (matchedUser is not null) return matchedUser.FullName;
        return IsRoleDisplayLabel(display) ? fallback : display;
    }

    public static bool IsKnownAdminAlias(string? value)
    {
        var normalized = value?.Trim();
        return !string.IsNullOrWhiteSpace(normalized) &&
            AdminAliases.Any(alias => alias.Equals(normalized, StringComparison.OrdinalIgnoreCase));
    }

    public static bool IsRoleDisplayLabel(string? value)
    {
        var display = value?.Trim();
        if (string.IsNullOrWhiteSpace(display)) return false;

        return AppRoles.AssignableRoles.Any(role => role.Label.Equals(display, StringComparison.OrdinalIgnoreCase)) ||
            AppRoles.IsAllowedStoredRole(display) ||
            display.Equals(AppRoles.LegacyEmployee, StringComparison.OrdinalIgnoreCase) ||
            display.Equals(AppRoles.LegacyStaff, StringComparison.OrdinalIgnoreCase);
    }

    private static bool Matches(string value, string? candidate) =>
        !string.IsNullOrWhiteSpace(candidate) &&
        value.Equals(candidate.Trim(), StringComparison.OrdinalIgnoreCase);
}
