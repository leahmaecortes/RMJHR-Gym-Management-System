using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using RMJHR_Gym_Management_System.Data;
using RMJHR_Gym_Management_System.Models;

namespace RMJHR_Gym_Management_System.Services;

public sealed class UserManagementService : IUserManagementService
{
    private readonly ApplicationDbContext _db;
    private readonly IAppDateTimeProvider _clock;

    public UserManagementService(ApplicationDbContext db, IAppDateTimeProvider clock)
    {
        _db = db;
        _clock = clock;
    }

    public IReadOnlyList<UserAccountSummary> GetUsers(string? searchTerm = null, string? roleFilter = null, string? statusFilter = null)
    {
        var query = _db.Users.AsNoTracking().AsQueryable();
        var search = searchTerm?.Trim();
        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(item =>
                item.FullName.Contains(search) ||
                item.Username.Contains(search) ||
                item.Email.Contains(search));
        }

        var normalizedRoleFilter = string.IsNullOrWhiteSpace(roleFilter) ? string.Empty : StaffDisplayName.NormalizeStoredRole(roleFilter);
        if (StaffDisplayName.IsAllowedStoredRole(roleFilter))
        {
            query = normalizedRoleFilter == AppRoles.PaymentsMembershipStaff
                ? query.Where(item =>
                    item.Role == AppRoles.PaymentsMembershipStaff ||
                    item.Role == AppRoles.LegacyEmployee ||
                    item.Role == AppRoles.LegacyStaff)
                : query.Where(item => item.Role == normalizedRoleFilter);
        }

        if (statusFilter == "Active") query = query.Where(item => item.IsActive);
        if (statusFilter == "Inactive") query = query.Where(item => !item.IsActive);

        return query
            .OrderBy(item => item.FullName)
            .ThenBy(item => item.Username)
            .Select(item => ToSummary(item))
            .ToList();
    }

    public UserAccountSummary? GetUser(int id)
    {
        var user = _db.Users.AsNoTracking().SingleOrDefault(item => item.Id == id);
        return user is null ? null : ToSummary(user);
    }

    public UserManagementResult CreateUser(CreateUserAccountForm form)
    {
        var validation = ValidateUserForm(form);
        if (!validation.Success) return validation;
        if (string.IsNullOrWhiteSpace(form.Password)) return UserManagementResult.Fail("Password is required.", nameof(CreateUserAccountForm.Password));
        if (form.Password != form.ConfirmPassword) return UserManagementResult.Fail("Passwords do not match.", nameof(CreateUserAccountForm.ConfirmPassword));
        if (form.Password.Length < 6) return UserManagementResult.Fail("Password must be at least 6 characters.", nameof(CreateUserAccountForm.Password));

        var username = form.Username.Trim();
        var email = form.Email.Trim();
        if (UsernameExists(username)) return UserManagementResult.Fail("Username is already in use.", nameof(CreateUserAccountForm.Username));
        if (EmailExists(email)) return UserManagementResult.Fail("Email address is already in use.", nameof(CreateUserAccountForm.Email));

        _db.Users.Add(new User
        {
            FullName = form.FullName.Trim(),
            Username = username,
            Email = email,
            Role = NormalizeRole(form.Role),
            IsActive = true,
            Password = AttendanceQueueAuthService.HashPassword(form.Password),
            CreatedAt = _clock.Now
        });
        _db.SaveChanges();
        return UserManagementResult.Ok("User account created successfully.");
    }

    public UserManagementResult UpdateUser(UserAccountForm form, int currentUserId)
    {
        var validation = ValidateUserForm(form);
        if (!validation.Success) return validation;

        var user = _db.Users.SingleOrDefault(item => item.Id == form.Id);
        if (user is null) return UserManagementResult.Fail("User account could not be found.");

        var username = form.Username.Trim();
        var email = form.Email.Trim();
        if (UsernameExists(username, user.Id)) return UserManagementResult.Fail("Username is already in use.", nameof(UserAccountForm.Username));
        if (EmailExists(email, user.Id)) return UserManagementResult.Fail("Email address is already in use.", nameof(UserAccountForm.Email));

        var requestedActive = form.IsActive;
        if (user.Id == currentUserId && !requestedActive) return UserManagementResult.Fail("You cannot deactivate your own account.");
        if (user.Id == currentUserId && !string.Equals(AppRoles.NormalizeStoredRole(form.Role), AppRoles.Admin, StringComparison.OrdinalIgnoreCase))
            return UserManagementResult.Fail("You cannot remove your own Admin role.");

        user.FullName = form.FullName.Trim();
        user.Username = username;
        user.Email = email;
        user.Role = NormalizeRole(form.Role);
        user.IsActive = requestedActive;
        _db.SaveChanges();
        return UserManagementResult.Ok("User account updated successfully.");
    }

    public UserManagementResult SetUserActive(int id, bool isActive, int currentUserId)
    {
        var user = _db.Users.SingleOrDefault(item => item.Id == id);
        if (user is null) return UserManagementResult.Fail("User account could not be found.");
        if (id == currentUserId && !isActive) return UserManagementResult.Fail("You cannot deactivate your own account.");

        user.IsActive = isActive;
        _db.SaveChanges();
        return UserManagementResult.Ok(isActive ? "User account activated successfully." : "User account deactivated successfully.");
    }

    public UserManagementResult ResetPassword(ResetUserPasswordForm form)
    {
        if (form.NewPassword != form.ConfirmPassword) return UserManagementResult.Fail("Passwords do not match.", nameof(ResetUserPasswordForm.ConfirmPassword));
        if (string.IsNullOrWhiteSpace(form.NewPassword) || form.NewPassword.Length < 6)
            return UserManagementResult.Fail("Password must be at least 6 characters.", nameof(ResetUserPasswordForm.NewPassword));

        var user = _db.Users.SingleOrDefault(item => item.Id == form.Id);
        if (user is null) return UserManagementResult.Fail("User account could not be found.");

        user.Password = AttendanceQueueAuthService.HashPassword(form.NewPassword);
        _db.SaveChanges();
        return UserManagementResult.Ok("Password updated successfully.");
    }

    private static UserAccountSummary ToSummary(User user) => new(
        user.Id,
        user.FullName,
        user.Username,
        user.Email,
        user.Role,
        user.IsActive,
        user.CreatedAt);

    private UserManagementResult ValidateUserForm(UserAccountForm form)
    {
        if (string.IsNullOrWhiteSpace(form.FullName)) return UserManagementResult.Fail("Full name is required.", nameof(UserAccountForm.FullName));
        if (string.IsNullOrWhiteSpace(form.Username)) return UserManagementResult.Fail("Username is required.", nameof(UserAccountForm.Username));
        if (string.IsNullOrWhiteSpace(form.Email)) return UserManagementResult.Fail("Email address is required.", nameof(UserAccountForm.Email));
        if (!new EmailAddressAttribute().IsValid(form.Email.Trim())) return UserManagementResult.Fail("Enter a valid email address.", nameof(UserAccountForm.Email));
        if (string.IsNullOrWhiteSpace(form.Role)) return UserManagementResult.Fail("Role is required.", nameof(UserAccountForm.Role));
        if (!StaffDisplayName.IsAllowedStoredRole(form.Role)) return UserManagementResult.Fail("Select a valid role.", nameof(UserAccountForm.Role));
        return UserManagementResult.Ok(string.Empty);
    }

    private bool UsernameExists(string username, int? excludingId = null) =>
        _db.Users.Any(item => item.Username.ToUpper() == username.ToUpper() && (excludingId == null || item.Id != excludingId));

    private bool EmailExists(string email, int? excludingId = null) =>
        _db.Users.Any(item => item.Email.ToUpper() == email.ToUpper() && (excludingId == null || item.Id != excludingId));

    private static string NormalizeRole(string role) => StaffDisplayName.NormalizeStoredRole(role);
}
