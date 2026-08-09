using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RJHMR_Gym_Management_System.Models;
using RJHMR_Gym_Management_System.Services;

namespace RJHMR_Gym_Management_System.Pages;

public class MembersModel : PageModel
{
    private readonly IMembershipService _membershipService;

    public MembersModel(IMembershipService membershipService) => _membershipService = membershipService;

    [BindProperty(SupportsGet = true)] public string SearchTerm { get; set; } = string.Empty;
    [BindProperty(SupportsGet = true)] public int? MembershipTypeFilter { get; set; }
    [BindProperty(SupportsGet = true)] public string StatusFilter { get; set; } = string.Empty;
    [BindProperty(SupportsGet = true)] public string TypeSearchTerm { get; set; } = string.Empty;
    [BindProperty(SupportsGet = true)] public string TypeStatusFilter { get; set; } = string.Empty;
    [BindProperty(SupportsGet = true)] public string TypeCategoryFilter { get; set; } = string.Empty;
    [BindProperty(SupportsGet = true)] public string TypeSortBy { get; set; } = string.Empty;

    [BindProperty] public MemberEnrollmentForm NewMember { get; set; } = new() { StartDate = DateTime.Today };
    [BindProperty] public MemberEditForm EditMember { get; set; } = new();
    [BindProperty] public MembershipTypeForm MembershipTypeForm { get; set; } = new();
    [BindProperty] public WalkInRateForm WalkInRateForm { get; set; } = new();

    public MembershipManagementData MemberData { get; private set; } = null!;
    public IReadOnlyList<MembershipTypeSummary> ActiveMembershipTypes { get; private set; } = Array.Empty<MembershipTypeSummary>();
    public IReadOnlyList<MembershipTypeSummary> ActiveSubscriptionMembershipTypes { get; private set; } = Array.Empty<MembershipTypeSummary>();
    public bool CanManageMembershipTypes => User?.Identity?.IsAuthenticated != true || User.IsInRole("Admin");

    [TempData] public string? StatusMessage { get; set; }

    public void OnGet() => ResolvePageState();

    public JsonResult OnGetData()
    {
        ResolvePageState();
        return DataResponse();
    }

    public JsonResult OnGetMembershipType(int id) => new(_membershipService.GetMembershipType(id));

    public IActionResult OnGetMember(int id)
    {
        var member = _membershipService.GetMemberDetails(id);
        if (member is null) return NotFound(new { success = false, message = "The selected member was not found." });
        return new JsonResult(new { success = true, member = ToMemberDetails(member) });
    }

    public IActionResult OnPostAddMember()
    {
        RemoveUnrelatedModelStateErrors(nameof(NewMember));
        var result = _membershipService.EnrollMember(NewMember, User.Identity?.Name);
        return ResultResponse(result);
    }

    public IActionResult OnPostUpdateMember()
    {
        RemoveUnrelatedModelStateErrors(nameof(EditMember));
        var result = _membershipService.UpdateMember(EditMember, User.Identity?.Name);
        return ResultResponse(result);
    }

    public IActionResult OnPostDeleteMember(int id)
    {
        var result = _membershipService.DeleteMember(id, User.Identity?.Name);
        return ResultResponse(result);
    }

    public IActionResult OnPostAddMembershipType()
    {
        if (!CanManageMembershipTypes) return Forbid();
        var result = _membershipService.AddMembershipType(MembershipTypeForm, User.Identity?.Name);
        return ResultResponse(result);
    }

    public IActionResult OnPostUpdateMembershipType()
    {
        if (!CanManageMembershipTypes) return Forbid();
        var result = _membershipService.UpdateMembershipType(MembershipTypeForm, User.Identity?.Name);
        return ResultResponse(result);
    }

    public IActionResult OnPostUpdateWalkInRate()
    {
        if (!CanManageMembershipTypes) return Forbid();
        var result = _membershipService.UpdateWalkInRate(WalkInRateForm, User.Identity?.Name);
        return ResultResponse(result);
    }

    public IActionResult OnPostToggleMembershipType(int id, bool isActive, string? rowVersion)
    {
        if (!CanManageMembershipTypes) return Forbid();
        var result = _membershipService.SetMembershipTypeActive(id, isActive, rowVersion, User.Identity?.Name);
        return ResultResponse(result);
    }

    public IActionResult OnPostDeleteMembershipType(int id)
    {
        if (!CanManageMembershipTypes) return Forbid();
        var result = _membershipService.DeleteMembershipType(id);
        return ResultResponse(result);
    }

    public JsonResult OnGetPreviewExpiration(int membershipTypeId, DateTime startDate, int? memberId = null)
    {
        var type = _membershipService.GetMembershipType(membershipTypeId);
        if (type is null) return new JsonResult(new { success = false, message = "Membership type not found." });
        var effectiveStartDate = memberId is > 0 ? _membershipService.CalculateRenewalStartDate(memberId.Value) : startDate.Date;
        return new JsonResult(new
        {
            success = true,
            price = type.Price,
            duration = $"{type.DurationValue} {type.DurationUnit}{(type.DurationValue == 1 ? string.Empty : "s")}",
            startDate = effectiveStartDate.ToString("yyyy-MM-dd"),
            expirationDate = _membershipService.CalculateExpiration(effectiveStartDate, type.DurationValue, type.DurationUnit).ToString("yyyy-MM-dd"),
            planCategory = MembershipPlanCategories.Display(type.PlanCategory)
        });
    }

    private IActionResult ResultResponse(MembershipOperationResult result)
    {
        var isAjax = Request.Headers.XRequestedWith == "XMLHttpRequest";
        if (!result.Success)
        {
            if (isAjax) return new JsonResult(new { success = false, message = result.Message, errors = result.Errors ?? new Dictionary<string, string[]> { [string.Empty] = [result.Message] } });
            StatusMessage = result.Message.Length > 0 ? result.Message : string.Join(" ", result.Errors?.Values.SelectMany(item => item) ?? []);
            ResolvePageState();
            return Page();
        }

        if (isAjax)
        {
            ResolvePageState();
            return DataResponse(result.Message, result.Payload);
        }

        StatusMessage = result.Message;
        return RedirectToPage();
    }

    private JsonResult DataResponse(string? message = null, object? payload = null) => new(new
    {
        success = true,
        message,
        members = MemberData.Members.Select(ToMember),
        membershipTypes = MemberData.MembershipTypes.Select(ToMembershipType),
        activeMembershipTypes = ActiveMembershipTypes.Select(ToMembershipType),
        activeSubscriptionMembershipTypes = ActiveSubscriptionMembershipTypes.Select(ToMembershipType),
        receipt = payload is MembershipReceiptSummary receipt ? ToReceipt(receipt) : null,
        statistics = new
        {
            totalMembers = MemberData.TotalMembers,
            activeMembers = MemberData.ActiveMembers,
            nearExpiryMembers = MemberData.NearExpiryMembers,
            expiredMembers = MemberData.ExpiredMembers,
            walkInMembers = MemberData.WalkInMembers,
            subscriptionMembers = MemberData.SubscriptionMembers
        }
    });

    private void ResolvePageState()
    {
        MemberData = _membershipService.GetMembershipManagementData(SearchTerm, MembershipTypeFilter, StatusFilter);
        ActiveMembershipTypes = _membershipService.GetActiveMembershipTypes();
        ActiveSubscriptionMembershipTypes = _membershipService.GetActiveSubscriptionMembershipTypes();
    }

    private static object ToMember(MembershipMemberSummary item) => new
    {
        id = item.Id,
        memberCode = item.MemberCode,
        fullName = item.FullName,
        membershipType = item.MembershipType,
        planCategory = item.PlanCategory,
        planCategoryDisplay = MembershipPlanCategories.Display(item.PlanCategory),
        startDate = item.StartDate.ToString("yyyy-MM-dd"),
        expirationDate = item.ExpirationDate.ToString("yyyy-MM-dd"),
        status = item.Status,
        price = item.Price,
        amountPaid = item.AmountPaid,
        paymentStatus = item.PaymentStatus
    };

    private static object ToMemberDetails(MemberDetailsSummary item) => new
    {
        id = item.Id,
        memberCode = item.MemberCode,
        firstName = item.FirstName,
        lastName = item.LastName,
        fullName = item.FullName,
        gender = item.Gender,
        birthDate = item.BirthDate.ToString("yyyy-MM-dd"),
        birthDateDisplay = item.BirthDate.ToString("MMM d, yyyy"),
        contactNumber = item.ContactNumber,
        address = item.Address,
        membershipType = item.MembershipType,
        planCategory = item.PlanCategory,
        planCategoryDisplay = MembershipPlanCategories.Display(item.PlanCategory),
        membershipPrice = item.MembershipPrice,
        startDate = item.StartDate.ToString("yyyy-MM-dd"),
        startDateDisplay = item.StartDate.ToString("MMM d, yyyy"),
        expirationDate = item.ExpirationDate.ToString("yyyy-MM-dd"),
        expirationDateDisplay = item.ExpirationDate.ToString("MMM d, yyyy"),
        membershipStatus = item.MembershipStatus,
        amountPaid = item.AmountPaid,
        paymentStatus = item.PaymentStatus,
        paymentMethod = item.PaymentMethod,
        currentMembership = item.CurrentMembership,
        createdDate = item.CreatedDate.ToString("MMM d, yyyy"),
        createdBy = item.CreatedBy,
        isActive = item.IsActive,
        membershipHistory = item.MembershipHistory.Select(history => new
        {
            membershipType = history.MembershipType,
            startDate = history.StartDate.ToString("yyyy-MM-dd"),
            startDateDisplay = history.StartDate.ToString("MMM d, yyyy"),
            expirationDate = history.ExpirationDate.ToString("yyyy-MM-dd"),
            expirationDateDisplay = history.ExpirationDate.ToString("MMM d, yyyy"),
            status = history.Status,
            amountPaid = history.AmountPaid,
            paymentStatus = history.PaymentStatus
        })
    };
    private static object ToMembershipType(MembershipTypeSummary item) => new
    {
        id = item.Id,
        name = item.Name,
        description = item.Description,
        planCategory = item.PlanCategory,
        planCategoryDisplay = MembershipPlanCategories.Display(item.PlanCategory),
        price = item.Price,
        durationValue = item.DurationValue,
        durationUnit = item.DurationUnit,
        isSubscription = item.IsSubscription,
        isActive = item.IsActive,
        activeMembers = item.ActiveMembers,
        canDelete = item.CanDelete,
        rowVersion = item.RowVersion is null ? string.Empty : Convert.ToBase64String(item.RowVersion)
    };

    private static object ToReceipt(MembershipReceiptSummary item) => new
    {
        gymName = item.GymName,
        receiptNumber = item.ReceiptNumber,
        transactionNumber = item.TransactionNumber,
        transactionDate = item.TransactionDate.ToString("MM/dd/yyyy hh:mm tt"),
        memberCode = item.MemberCode,
        memberName = item.MemberName,
        contactNumber = item.ContactNumber,
        previousMembershipType = item.PreviousMembershipType,
        membershipType = item.MembershipType,
        membershipDuration = item.MembershipDuration,
        startDate = item.StartDate.ToString("MM/dd/yyyy"),
        expirationDate = item.ExpirationDate.ToString("MM/dd/yyyy"),
        membershipPrice = item.MembershipPrice,
        tax = item.Tax,
        discount = item.Discount,
        subtotal = item.Subtotal,
        totalAmount = item.TotalAmount,
        amountPaid = item.AmountPaid,
        cashReceived = item.CashReceived,
        change = item.Change,
        paymentStatus = item.PaymentStatus,
        paymentMethod = item.PaymentMethod,
        gCashReferenceNumber = item.GCashReferenceNumber,
        showCashDetails = string.Equals(item.PaymentMethod, "Cash", StringComparison.OrdinalIgnoreCase),
        cashierName = item.CashierName,
        thankYouMessage = item.ThankYouMessage
    };

    private void RemoveUnrelatedModelStateErrors(string propertyPrefix)
    {
        foreach (var key in ModelState.Keys.Where(key => !key.Equals(propertyPrefix, StringComparison.OrdinalIgnoreCase) && !key.StartsWith(propertyPrefix + ".", StringComparison.OrdinalIgnoreCase)).ToList())
            ModelState.Remove(key);
    }
}





