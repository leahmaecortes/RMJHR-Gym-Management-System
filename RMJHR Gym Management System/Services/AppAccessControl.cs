using System.Security.Claims;

namespace RMJHR_Gym_Management_System.Services;

public static class AppRoles
{
    public const string Admin = "Admin";
    public const string PaymentsMembershipStaff = "payments_membership_staff";
    public const string EquipmentInventoryStaff = "equipment_inventory_staff";
    public const string LegacyEmployee = "Employee";
    public const string LegacyStaff = "Staff";

    public static readonly IReadOnlyList<RoleOption> AssignableRoles =
    [
        new(Admin, "Admin"),
        new(PaymentsMembershipStaff, "Membership & Payments Staff"),
        new(EquipmentInventoryStaff, "Equipment & Inventory Staff")
    ];

    public static string NormalizeStoredRole(string? role)
    {
        var value = role?.Trim();
        if (string.IsNullOrWhiteSpace(value)) return PaymentsMembershipStaff;
        if (value.Equals(Admin, StringComparison.OrdinalIgnoreCase)) return Admin;
        if (value.Equals(EquipmentInventoryStaff, StringComparison.OrdinalIgnoreCase)) return EquipmentInventoryStaff;
        if (value.Equals(PaymentsMembershipStaff, StringComparison.OrdinalIgnoreCase) ||
            value.Equals(LegacyEmployee, StringComparison.OrdinalIgnoreCase) ||
            value.Equals(LegacyStaff, StringComparison.OrdinalIgnoreCase))
            return PaymentsMembershipStaff;

        return value;
    }

    public static bool IsAllowedStoredRole(string? role)
    {
        if (string.IsNullOrWhiteSpace(role)) return false;

        var normalized = NormalizeStoredRole(role);
        return normalized is Admin or PaymentsMembershipStaff or EquipmentInventoryStaff;
    }

    public static string Label(string? role)
    {
        var normalized = NormalizeStoredRole(role);
        return normalized switch
        {
            Admin => "Admin",
            PaymentsMembershipStaff => "Membership & Payments Staff",
            EquipmentInventoryStaff => "Equipment & Inventory Staff",
            _ => "Staff"
        };
    }
}

public sealed record RoleOption(string Value, string Label);

public static class AppPolicies
{
    public const string CanAccessMemberships = nameof(CanAccessMemberships);
    public const string CanAccessPayments = nameof(CanAccessPayments);
    public const string CanAccessEquipment = nameof(CanAccessEquipment);
    public const string CanManageInventory = nameof(CanManageInventory);
    public const string CanAccessReports = nameof(CanAccessReports);
    public const string CanAccessMembershipReports = nameof(CanAccessMembershipReports);
    public const string CanAccessInventoryReports = nameof(CanAccessInventoryReports);
    public const string CanManageUsers = nameof(CanManageUsers);
    public const string AdminOnly = nameof(AdminOnly);
}

public static class AppPermissions
{
    public static bool IsAdmin(ClaimsPrincipal? user) => IsInNormalizedRole(user, AppRoles.Admin);

    public static bool CanAccessMemberships(ClaimsPrincipal? user) =>
        IsAdmin(user) || IsInNormalizedRole(user, AppRoles.PaymentsMembershipStaff);

    public static bool CanAccessPayments(ClaimsPrincipal? user) => CanAccessMemberships(user);

    public static bool CanAccessEquipment(ClaimsPrincipal? user) =>
        IsAdmin(user) || IsInNormalizedRole(user, AppRoles.EquipmentInventoryStaff);

    public static bool CanManageInventory(ClaimsPrincipal? user) => CanAccessEquipment(user);

    public static bool CanAccessMembershipReports(ClaimsPrincipal? user) => CanAccessMemberships(user);

    public static bool CanAccessInventoryReports(ClaimsPrincipal? user) => CanAccessEquipment(user);

    public static bool CanAccessReports(ClaimsPrincipal? user) =>
        CanAccessMembershipReports(user) || CanAccessInventoryReports(user);

    public static bool CanManageUsers(ClaimsPrincipal? user) => IsAdmin(user);

    public static string DefaultPageForRole(string? role) =>
        AppRoles.NormalizeStoredRole(role) switch
        {
            AppRoles.Admin => "/Continue",
            AppRoles.EquipmentInventoryStaff => "/Equipment",
            _ => "/Members"
        };

    private static bool IsInNormalizedRole(ClaimsPrincipal? user, string role) =>
        user?.Identity?.IsAuthenticated == true &&
        string.Equals(
            AppRoles.NormalizeStoredRole(user.FindFirstValue(ClaimTypes.Role)),
            role,
            StringComparison.OrdinalIgnoreCase);
}
