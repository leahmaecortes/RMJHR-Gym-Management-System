using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RMJHR_Gym_Management_System.Models;
using RMJHR_Gym_Management_System.Services;

namespace RMJHR_Gym_Management_System.Pages;

public class MembershipTypesModel : PageModel
{
    private readonly IMembershipService _membershipService;

    public MembershipTypesModel(IMembershipService membershipService) => _membershipService = membershipService;

    [BindProperty(SupportsGet = true)] public string TypeSearchTerm { get; set; } = string.Empty;
    [BindProperty(SupportsGet = true)] public string TypeStatusFilter { get; set; } = string.Empty;
    [BindProperty(SupportsGet = true)] public string TypeCategoryFilter { get; set; } = string.Empty;
    [BindProperty(SupportsGet = true)] public string TypeSortBy { get; set; } = string.Empty;

    [BindProperty] public MembershipTypeForm MembershipTypeForm { get; set; } = new();
    [BindProperty] public WalkInRateForm WalkInRateForm { get; set; } = new();

    public IReadOnlyList<MembershipTypeSummary> MembershipTypes { get; private set; } = Array.Empty<MembershipTypeSummary>();
    public bool CanManageMembershipTypes => User?.Identity?.IsAuthenticated != true || User.IsInRole("Admin");

    [TempData] public string? StatusMessage { get; set; }

    public void OnGet() => ResolvePageState();

    public IActionResult OnPostAddMembershipType()
    {
        if (!CanManageMembershipTypes) return Forbid();
        var result = _membershipService.AddMembershipType(MembershipTypeForm, OperatorDisplayRole());
        return ResultResponse(result);
    }

    public IActionResult OnPostUpdateMembershipType()
    {
        if (!CanManageMembershipTypes) return Forbid();
        var result = _membershipService.UpdateMembershipType(MembershipTypeForm, OperatorDisplayRole());
        return ResultResponse(result);
    }

    public IActionResult OnPostUpdateWalkInRate()
    {
        if (!CanManageMembershipTypes) return Forbid();
        var result = _membershipService.UpdateWalkInRate(WalkInRateForm, OperatorDisplayRole());
        return ResultResponse(result);
    }

    public IActionResult OnPostToggleMembershipType(int id, bool isActive, string? rowVersion)
    {
        if (!CanManageMembershipTypes) return Forbid();
        var result = _membershipService.SetMembershipTypeActive(id, isActive, rowVersion, OperatorDisplayRole());
        return ResultResponse(result);
    }

    public IActionResult OnPostDeleteMembershipType(int id)
    {
        if (!CanManageMembershipTypes) return Forbid();
        var result = _membershipService.DeleteMembershipType(id);
        return ResultResponse(result);
    }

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

    private void ResolvePageState()
    {
        MembershipTypes = _membershipService.GetMembershipTypes(TypeSearchTerm, TypeStatusFilter, TypeCategoryFilter, TypeSortBy);
    }

    private string OperatorDisplayRole() => StaffDisplayName.FromClaims(User, "System");
}
