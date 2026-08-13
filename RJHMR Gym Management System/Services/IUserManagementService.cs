using System.ComponentModel.DataAnnotations;

namespace RMJHR_Gym_Management_System.Services;

public sealed record UserAccountSummary(
    int Id,
    string FullName,
    string Username,
    string Email,
    string Role,
    bool IsActive,
    DateTime CreatedAt);

public sealed record UserManagementResult(bool Success, string Message)
{
    public static UserManagementResult Ok(string message) => new(true, message);
    public static UserManagementResult Fail(string message) => new(false, message);
}

public class UserAccountForm
{
    public int Id { get; set; }

    [Required, MaxLength(100)]
    public string FullName { get; set; } = string.Empty;

    [Required, MaxLength(50)]
    public string Username { get; set; } = string.Empty;

    [Required, EmailAddress, MaxLength(254)]
    public string Email { get; set; } = string.Empty;

    [Required]
    public string Role { get; set; } = "Employee";

    public bool IsActive { get; set; } = true;
}

public sealed class CreateUserAccountForm : UserAccountForm
{
    [Required, MinLength(6)]
    public string Password { get; set; } = string.Empty;

    [Required, Compare(nameof(Password), ErrorMessage = "Password confirmation must match.")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public sealed class ResetUserPasswordForm
{
    [Required]
    public int Id { get; set; }

    [Required, MinLength(6)]
    public string NewPassword { get; set; } = string.Empty;

    [Required, Compare(nameof(NewPassword), ErrorMessage = "Password confirmation must match.")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public interface IUserManagementService
{
    IReadOnlyList<UserAccountSummary> GetUsers(string? searchTerm = null, string? roleFilter = null, string? statusFilter = null);
    UserAccountSummary? GetUser(int id);
    UserManagementResult CreateUser(CreateUserAccountForm form);
    UserManagementResult UpdateUser(UserAccountForm form, int currentUserId);
    UserManagementResult SetUserActive(int id, bool isActive, int currentUserId);
    UserManagementResult ResetPassword(ResetUserPasswordForm form);
}
