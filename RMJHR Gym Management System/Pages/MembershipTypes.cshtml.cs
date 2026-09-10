using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System.Security.Claims;
using RMJHR_Gym_Management_System.Models;
using RMJHR_Gym_Management_System.Services;

namespace RMJHR_Gym_Management_System.Pages;

// Handles membership type management and pricing updates
public class MembershipTypesModel : PageModel
{
    private readonly IMembershipService _membershipService;

    // Injects membership service
    public MembershipTypesModel(IMembershipService membershipService) => _membershipService = membershipService;

    // Membership type filters
    [BindProperty(SupportsGet = true)] public string TypeSearchTerm { get; set; } = string.Empty;
    [BindProperty(SupportsGet = true)] public string TypeStatusFilter { get; set; } = string.Empty;
    [BindProperty(SupportsGet = true)] public string TypeCategoryFilter { get; set; } = string.Empty;
    [BindProperty(SupportsGet = true)] public string TypeSortBy { get; set; } = string.Empty;

    // Forms for membership type and walk-in rate updates
    [BindProperty] public MembershipTypeForm MembershipTypeForm { get; set; } = new();
    [BindProperty] public WalkInRateForm WalkInRateForm { get; set; } = new();

    // Stores membership types displayed on the page
    public IReadOnlyList<MembershipTypeSummary> MembershipTypes { get; private set; } = Array.Empty<MembershipTypeSummary>();
    // Only administrators can manage membership types
    public bool CanManageMembershipTypes => AppPermissions.IsAdmin(User);

    [TempData] public string? StatusMessage { get; set; }

    // Loads membership type data
    public void OnGet() => ResolvePageState();

    // Adds a new membership type
    public IActionResult OnPostAddMembershipType()
    {
        if (!CanManageMembershipTypes) return Forbid();
        var result = _membershipService.AddMembershipType(MembershipTypeForm, OperatorDisplayRole());
        return ResultResponse(result);
    }

    // Updates existing membership type information
    public IActionResult OnPostUpdateMembershipType()
    {
        if (!CanManageMembershipTypes) return Forbid();
        var result = _membershipService.UpdateMembershipType(MembershipTypeForm, OperatorDisplayRole());
        return ResultResponse(result);
    }

    // Updates walk-in pricing
    public IActionResult OnPostUpdateWalkInRate()
    {
        if (!CanManageMembershipTypes) return Forbid();
        var result = _membershipService.UpdateWalkInRate(WalkInRateForm, OperatorDisplayRole());
        return ResultResponse(result);
    }

    // Activates or deactivates a membership type
    public IActionResult OnPostToggleMembershipType(int id, bool isActive, string? rowVersion)
    {
        if (!CanManageMembershipTypes) return Forbid();
        var result = _membershipService.SetMembershipTypeActive(id, isActive, rowVersion, OperatorDisplayRole());
        return ResultResponse(result);
    }

    // Deletes a membership type
    public IActionResult OnPostDeleteMembershipType(int id)
    {
        if (!CanManageMembershipTypes) return Forbid();
        var result = _membershipService.DeleteMembershipType(id);
        return ResultResponse(result);
    }

    // Handles operation result messages
    private IActionResult ResultResponse(MembershipOperationResult result)
    {
        if (!result.Success)
        {
            StatusMessage = result.Message.Length > 0
                ? result.Message
                : string.Join(" ", result.Errors?.Values.SelectMany(item => item) ?? []);
            ResolvePageState();
            return Page();
        }

        StatusMessage = result.Message;
        return RedirectToPage();
    }

    // Loads membership types based on selected filters
    private void ResolvePageState()
    {
        MembershipTypes = _membershipService.GetMembershipTypes(TypeSearchTerm, TypeStatusFilter, TypeCategoryFilter, TypeSortBy);
    }

    private string OperatorDisplayRole() => AppRoles.Label(User.FindFirstValue(ClaimTypes.Role));
}
