using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System.Security.Claims;
using RMJHR_Gym_Management_System.Models;
using RMJHR_Gym_Management_System.Services;

namespace RMJHR_Gym_Management_System.Pages;

// Handles membership payments, walk-in payments, and renewals
public class PaymentsModel : PageModel
{
    private readonly IMembershipService _membershipService;
    private readonly IAppDateTimeProvider _clock;

    // Injects membership service and date provider
    public PaymentsModel(IMembershipService membershipService, IAppDateTimeProvider clock)
    {
        _membershipService = membershipService;
        _clock = clock;
    }
    // Payment search and form data
    [BindProperty(SupportsGet = true)] public string SearchTerm { get; set; } = string.Empty;
    [BindProperty] public WalkInPaymentForm WalkInPayment { get; set; } = new();

    // Available membership options for payment processing
    public MembershipTypeSummary? WalkInMembershipType { get; private set; }
    public IReadOnlyList<MembershipTypeSummary> ActiveSubscriptionMembershipTypes { get; private set; } = Array.Empty<MembershipTypeSummary>();
    public DateTime LocalToday => _clock.Today;
    public DateTime LocalNow => _clock.Now;

    [TempData] public string? StatusMessage { get; set; }

    // Loads payment page data
    public void OnGet() => ResolvePageState();

    // Searches members for payment processing
    public JsonResult OnGetSearchMembers(string searchTerm)
    {
        var memberData = _membershipService.GetMembershipManagementData(searchTerm);
        return new JsonResult(new
        {
            success = true,
            members = memberData.Members.Select(ToMemberSearch)
        });
    }

    // Retrieves selected member information
    public IActionResult OnGetMember(int id)
    {
        var member = _membershipService.GetMemberDetails(id);
        if (member is null) return NotFound(new { success = false, message = "The selected member was not found." });
        return new JsonResult(new { success = true, member = ToMemberDetails(member) });
    }

    // Retrieves membership type details
    public JsonResult OnGetMembershipType(int id) => new(_membershipService.GetMembershipType(id));

    // Calculates membership expiration preview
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

    // Processes walk-in customer payment
    public IActionResult OnPostWalkInPayment()
    {
        var result = _membershipService.ProcessWalkInPayment(WalkInPayment, OperatorDisplayRole());
        return ResultResponse(result);
    }

    // Processes membership renewal payment
    public IActionResult OnPostRenewMember(int memberId, int membershipTypeId, decimal amountPaid, string paymentType = "Cash", string? gCashReferenceNumber = null)
    {
        var result = _membershipService.RenewMember(memberId, membershipTypeId, amountPaid, paymentType, gCashReferenceNumber, OperatorDisplayRole());
        return ResultResponse(result);
    }

    // Loads available payment options
    private void ResolvePageState()
    {
        if (WalkInPayment.WalkInDate is null) WalkInPayment = WalkInPayment with { WalkInDate = _clock.Today };
        WalkInMembershipType = _membershipService.GetMembershipTypes(statusFilter: "Active", categoryFilter: MembershipPlanCategories.WalkIn).FirstOrDefault();
        ActiveSubscriptionMembershipTypes = _membershipService.GetActiveSubscriptionMembershipTypes();
    }

    // Handles payment operation results
    private IActionResult ResultResponse(MembershipOperationResult result)
    {
        var isAjax = Request.Headers.XRequestedWith == "XMLHttpRequest";
        if (!result.Success)
        {
            if (isAjax) return new JsonResult(new { success = false, message = result.Message, errors = result.Errors ?? new Dictionary<string, string[]> { [string.Empty] = [result.Message] } });
            StatusMessage = result.Message;
            ResolvePageState();
            return Page();
        }

        if (isAjax) return new JsonResult(new { success = true, message = result.Message, receipt = result.Payload is MembershipReceiptSummary receipt ? ToReceipt(receipt) : null });

        StatusMessage = result.Message;
        return RedirectToPage();
    }

    private string OperatorDisplayRole() => AppRoles.Label(User.FindFirstValue(ClaimTypes.Role));

    private static object ToMemberSearch(MembershipMemberSummary item) => new
    {
        id = item.Id,
        memberCode = item.MemberCode,
        fullName = item.FullName,
        membershipType = item.MembershipType,
        planCategory = item.PlanCategory,
        status = item.Status,
        startDate = item.StartDate.ToString("yyyy-MM-dd"),
        expirationDate = item.ExpirationDate.ToString("yyyy-MM-dd")
    };

    private static object ToMemberDetails(MemberDetailsSummary item) => new
    {
        id = item.Id,
        memberCode = item.MemberCode,
        fullName = item.FullName,
        contactNumber = item.ContactNumber,
        gender = item.Gender,
        address = item.Address,
        membershipType = item.MembershipType,
        membershipStatus = item.MembershipStatus,
        membershipPrice = item.MembershipPrice,
        startDateDisplay = item.StartDate.ToString("MMM d, yyyy"),
        expirationDateDisplay = item.ExpirationDate.ToString("MMM d, yyyy"),
        currentMembership = item.CurrentMembership
        ,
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
}
