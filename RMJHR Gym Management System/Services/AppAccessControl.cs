using System.Security.Claims;
using System.Linq;

namespace RMJHR_Gym_Management_System.Services;

// Stores the user roles available in the system
public static class AppRoles
{
    // Full access role
    public const string Admin = "Admin";

    // Staff role for membership and payment tasks
    public const string PaymentsMembershipStaff = "payments_membership_staff";
    // Staff role for equipment and inventory tasks
    public const string EquipmentInventoryStaff = "equipment_inventory_staff";
    // Old role names kept for compatibility with existing users
    public const string LegacyEmployee = "Employee";
    public const string LegacyStaff = "Staff";

    public const string AdminLabel = "Admin";
    public const string PaymentsMembershipStaffLabel = "Membership and Payments Staff";
    public const string EquipmentInventoryStaffLabel = "Equipment and Inventory Staff";

    // Roles that can be assigned to users
    public static readonly IReadOnlyList<RoleOption> AssignableRoles =
    [
        new(Admin, AdminLabel),
        new(PaymentsMembershipStaff, PaymentsMembershipStaffLabel),
        new(EquipmentInventoryStaff, EquipmentInventoryStaffLabel)
    ];

    // Converts old or invalid role values into valid stored roles
    public static string NormalizeStoredRole(string? role)
    {
        var value = role?.Trim();
        // Uses default role if no role is provided
        if (string.IsNullOrWhiteSpace(value)) return PaymentsMembershipStaff;
        if (value.Equals(Admin, StringComparison.OrdinalIgnoreCase)) return Admin;
        if (value.Equals(EquipmentInventoryStaff, StringComparison.OrdinalIgnoreCase) ||
            value.Equals(EquipmentInventoryStaffLabel, StringComparison.OrdinalIgnoreCase) ||
            value.Equals("Equipment & Inventory Staff", StringComparison.OrdinalIgnoreCase))
            return EquipmentInventoryStaff;
        // Converts old staff roles into Membership and Payments Staff
        if (value.Equals(PaymentsMembershipStaff, StringComparison.OrdinalIgnoreCase) ||
            value.Equals(PaymentsMembershipStaffLabel, StringComparison.OrdinalIgnoreCase) ||
            IsMembershipStaffAlias(value) ||
            value.Equals(LegacyEmployee, StringComparison.OrdinalIgnoreCase) ||
            value.Equals(LegacyStaff, StringComparison.OrdinalIgnoreCase))
            return PaymentsMembershipStaff;

        return value;
    }

    private static bool IsMembershipStaffAlias(string value)
    {
        var compact = new string(value.Where(char.IsLetterOrDigit).ToArray());
        return compact.Equals("membershippaymentsstaff", StringComparison.OrdinalIgnoreCase) ||
            compact.Equals("paymentsmembershipstaff", StringComparison.OrdinalIgnoreCase) ||
            compact.Equals("membershipandpaymentsstaff", StringComparison.OrdinalIgnoreCase) ||
            compact.Equals("paymentsandmembershipstaff", StringComparison.OrdinalIgnoreCase);
    }

    // Checks if the stored role is allowed in the system
    public static bool IsAllowedStoredRole(string? role)
    {
        if (string.IsNullOrWhiteSpace(role)) return false;

        var normalized = NormalizeStoredRole(role);
        return normalized is Admin or PaymentsMembershipStaff or EquipmentInventoryStaff;
    }

    // Returns the readable role name for display
    public static string Label(string? role)
    {
        var normalized = NormalizeStoredRole(role);
        return normalized switch
        {
            Admin => AdminLabel,
            PaymentsMembershipStaff => PaymentsMembershipStaffLabel,
            EquipmentInventoryStaff => EquipmentInventoryStaffLabel,
            _ => "Staff"
        };
    }
}

// Stores role value and display name
public sealed record RoleOption(string Value, string Label);

// Stores access rules used by the application
public static class AppPolicies
{
    // Access membership pages
    public const string CanAccessMemberships = nameof(CanAccessMemberships);
    // Access payment pages
    public const string CanAccessPayments = nameof(CanAccessPayments);
    // Access equipment pages
    public const string CanAccessEquipment = nameof(CanAccessEquipment);
    // Manage inventory features
    public const string CanManageInventory = nameof(CanManageInventory);
    // Access reports
    public const string CanAccessReports = nameof(CanAccessReports);
    // Access membership reports
    public const string CanAccessMembershipReports = nameof(CanAccessMembershipReports);
    // Access inventory reports
    public const string CanAccessInventoryReports = nameof(CanAccessInventoryReports);
    // Manage user accounts
    public const string CanManageUsers = nameof(CanManageUsers);
    // Admin-only access
    public const string AdminOnly = nameof(AdminOnly);
}

// Handles permission checking based on user roles
public static class AppPermissions
{
    // Checks if the user is an administrator
    public static bool IsAdmin(ClaimsPrincipal? user) => IsInNormalizedRole(user, AppRoles.Admin);

    // Checks access to membership features
    public static bool CanAccessMemberships(ClaimsPrincipal? user) =>
        IsAdmin(user) || IsInNormalizedRole(user, AppRoles.PaymentsMembershipStaff);

    // Payments use the same access as memberships
    public static bool CanAccessPayments(ClaimsPrincipal? user) => CanAccessMemberships(user);

    // Checks access to equipment features
    public static bool CanAccessEquipment(ClaimsPrincipal? user) =>
        IsAdmin(user) || IsInNormalizedRole(user, AppRoles.EquipmentInventoryStaff);

    // Checks inventory management permission
    public static bool CanManageInventory(ClaimsPrincipal? user) => CanAccessEquipment(user);

    // Checks access to membership reports
    public static bool CanAccessMembershipReports(ClaimsPrincipal? user) => CanAccessMemberships(user);

    // Checks access to inventory reports
    public static bool CanAccessInventoryReports(ClaimsPrincipal? user) => CanAccessEquipment(user);

    // Checks if user can access any report
    public static bool CanAccessReports(ClaimsPrincipal? user) =>
        CanAccessMembershipReports(user) || CanAccessInventoryReports(user);

    // Only admin can manage users
    public static bool CanManageUsers(ClaimsPrincipal? user) => IsAdmin(user);

    // Returns the default page after login based on role
    public static string DefaultPageForRole(string? role) =>
        AppRoles.NormalizeStoredRole(role) switch
        {
            AppRoles.Admin => "/Continue",
            AppRoles.EquipmentInventoryStaff => "/Equipment",
            _ => "/Members"
        };

    // Checks if the logged-in user has the required role
    private static bool IsInNormalizedRole(ClaimsPrincipal? user, string role) =>
        user?.Identity?.IsAuthenticated == true &&
        string.Equals(
            AppRoles.NormalizeStoredRole(user.FindFirstValue(ClaimTypes.Role)),
            role,
            StringComparison.OrdinalIgnoreCase);
}
