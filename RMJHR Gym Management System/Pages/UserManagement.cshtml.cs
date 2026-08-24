using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RMJHR_Gym_Management_System.Services;

namespace RMJHR_Gym_Management_System.Pages;

// Handles user account management and role administration
public class UserManagementModel : PageModel
{
    private readonly IUserManagementService _userManagementService;

    // Injects user management service
    public UserManagementModel(IUserManagementService userManagementService) => _userManagementService = userManagementService;

    // User filtering options
    [BindProperty(SupportsGet = true)] public string SearchTerm { get; set; } = string.Empty;
    [BindProperty(SupportsGet = true)] public string RoleFilter { get; set; } = string.Empty;
    [BindProperty(SupportsGet = true)] public string StatusFilter { get; set; } = string.Empty;
    [BindProperty(SupportsGet = true)] public int? UserId { get; set; }

    // User account forms
    [BindProperty] public CreateUserAccountForm NewUser { get; set; } = new() { Role = AppRoles.PaymentsMembershipStaff, IsActive = true };
    [BindProperty] public UserAccountForm EditUser { get; set; } = new();
    [BindProperty] public ResetUserPasswordForm ResetPassword { get; set; } = new();

    // Stores users displayed on the page
    public IReadOnlyList<UserAccountSummary> Users { get; private set; } = Array.Empty<UserAccountSummary>();
    public bool OpenAddUserModal { get; private set; }

    [TempData] public string? StatusMessage { get; set; }
    [TempData] public bool IsErrorMessage { get; set; }

    // Loads user management page data
    public IActionResult OnGet()
    {
        if (!AppPermissions.CanManageUsers(User)) return Forbid();
        ResolvePageState();
        return Page();
    }

    // Creates a new user account
    public IActionResult OnPostAddUser()
    {
        if (!AppPermissions.CanManageUsers(User)) return Forbid();
        RemoveUnrelatedModelStateErrors(nameof(NewUser));
        if (!ModelState.IsValid) return PageWithMessage("Please correct the highlighted user details.", true, openAddUserModal: true);

        var result = _userManagementService.CreateUser(NewUser);
        if (result.Success) return ResultResponse(result);

        AddServiceModelError(nameof(NewUser), result);
        return PageWithMessage("Please correct the highlighted user details.", true, openAddUserModal: true);
    }

    // Updates existing user information
    public IActionResult OnPostUpdateUser()
    {
        if (!AppPermissions.CanManageUsers(User)) return Forbid();
        RemoveUnrelatedModelStateErrors(nameof(EditUser));
        if (!ModelState.IsValid) return PageWithMessage("Please correct the highlighted user details.", true);

        var result = _userManagementService.UpdateUser(EditUser, CurrentUserId());
        return ResultResponse(result);
    }

    // Activates or deactivates a user account
    public IActionResult OnPostToggleStatus(int id, bool isActive)
    {
        if (!AppPermissions.CanManageUsers(User)) return Forbid();
        var result = _userManagementService.SetUserActive(id, isActive, CurrentUserId());
        return ResultResponse(result);
    }

    // Resets user password
    public IActionResult OnPostResetPassword()
    {
        if (!AppPermissions.CanManageUsers(User)) return Forbid();
        RemoveUnrelatedModelStateErrors(nameof(ResetPassword));
        if (!ModelState.IsValid) return PageWithMessage("Please correct the password reset details.", true);

        var result = _userManagementService.ResetPassword(ResetPassword);
        return ResultResponse(result);
    }

    // Handles user operation results
    private IActionResult ResultResponse(UserManagementResult result)
    {
        if (!result.Success) return PageWithMessage(result.Message, true);

        StatusMessage = result.Message;
        IsErrorMessage = false;
        return RedirectToPage();
    }

    // Displays message and reloads page data
    private IActionResult PageWithMessage(string message, bool isError, bool openAddUserModal = false)
    {
        StatusMessage = message;
        IsErrorMessage = isError;
        OpenAddUserModal = openAddUserModal;
        ResolvePageState();
        return Page();
    }

    // Loads users based on filters
    private void ResolvePageState()
    {
        Users = _userManagementService.GetUsers(SearchTerm, RoleFilter, StatusFilter);
    }

    // Gets current logged-in user ID
    private int CurrentUserId() =>
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;

    // Removes validation errors from unrelated forms
    private void RemoveUnrelatedModelStateErrors(string propertyPrefix)
    {
        foreach (var key in ModelState.Keys.Where(key => !key.Equals(propertyPrefix, StringComparison.OrdinalIgnoreCase) && !key.StartsWith(propertyPrefix + ".", StringComparison.OrdinalIgnoreCase)).ToList())
            ModelState.Remove(key);
    }

    // Adds service validation error to form
    private void AddServiceModelError(string propertyPrefix, UserManagementResult result)
    {
        var key = string.IsNullOrWhiteSpace(result.FieldName) ? string.Empty : $"{propertyPrefix}.{result.FieldName}";
        ModelState.AddModelError(key, result.Message);
    }
}
