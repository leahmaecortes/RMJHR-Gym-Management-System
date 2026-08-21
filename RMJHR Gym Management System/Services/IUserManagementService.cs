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

public sealed record UserManagementResult(bool Success, string Message, string? FieldName = null)
{
    public static UserManagementResult Ok(string message) => new(true, message);
    public static UserManagementResult Fail(string message, string? fieldName = null) => new(false, message, fieldName);
}

public class UserAccountForm
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Full name is required.")]
    [StringLength(100)]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Username is required.")]
    [StringLength(50)]
    public string Username { get; set; } = string.Empty;

    [Required(ErrorMessage = "Email address is required.")]
    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    [StringLength(254)]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Role is required.")]
    public string Role { get; set; } = AppRoles.PaymentsMembershipStaff;

    public bool IsActive { get; set; } = true;
}

public sealed class CreateUserAccountForm : UserAccountForm
{
    [Required(ErrorMessage = "Password is required.")]
    [MinLength(6, ErrorMessage = "Password must be at least 6 characters.")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please confirm the password.")]
    [Compare(nameof(Password), ErrorMessage = "Passwords do not match.")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public sealed class ResetUserPasswordForm
{
    [Required]
    public int Id { get; set; }

    [Required(ErrorMessage = "Password is required.")]
    [MinLength(6, ErrorMessage = "Password must be at least 6 characters.")]
    public string NewPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please confirm the password.")]
    [Compare(nameof(NewPassword), ErrorMessage = "Passwords do not match.")]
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
