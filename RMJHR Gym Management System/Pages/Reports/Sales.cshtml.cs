using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RMJHR_Gym_Management_System.Services;

namespace RMJHR_Gym_Management_System.Pages.Reports;

// Handles sales report filtering, data retrieval, and receipt generation
public class SalesModel : PageModel
{
    // Allowed filter values for sales reports
    private static readonly string[] AllowedPaymentTypes = ["Registration", "Renewal", "Walk-In"];
    private static readonly string[] AllowedPaymentMethods = ["Cash", "GCash"];
    private static readonly string[] AllowedStatuses = ["Paid", "Voided", "Cancelled"];
    private readonly IMembershipService _membershipService;
    private readonly IAppDateTimeProvider _clock;

    // Injects membership service and date provider
    public SalesModel(IMembershipService membershipService, IAppDateTimeProvider clock)
    {
        _membershipService = membershipService;
        _clock = clock;
    }
    // Sales report filter inputs
    [BindProperty(SupportsGet = true)]
    public DateTime? SalesDateFrom { get; set; }

    [BindProperty(SupportsGet = true)]
    public DateTime? SalesDateTo { get; set; }

    [BindProperty(SupportsGet = true)]
    public string SalesPaymentType { get; set; } = string.Empty;

    [BindProperty(SupportsGet = true)]
    public int? SalesMembershipTypeId { get; set; }

    [BindProperty(SupportsGet = true)]
    public string SalesPaymentMethod { get; set; } = string.Empty;

    [BindProperty(SupportsGet = true)]
    public string SalesStatus { get; set; } = string.Empty;

    [BindProperty(SupportsGet = true)]
    public string SalesSearchTerm { get; set; } = string.Empty;

    [BindProperty(SupportsGet = true)]
    public int? PaymentId { get; set; }

    // Stores generated sales report results
    public SalesReportResult SalesReport { get; private set; } = new(Array.Empty<SalesReportRow>(), 0, 0, 0, 0, 0);

    // Stores available membership plans for filtering
    public IReadOnlyList<MembershipTypeSummary> MembershipTypes { get; private set; } = Array.Empty<MembershipTypeSummary>();
    public string ValidationMessage { get; private set; } = string.Empty;

    // Loads sales report based on selected filters
    public void OnGet()
    {
        MembershipTypes = _membershipService.GetActiveMembershipTypes();
        ApplyDefaultDateRange();
        NormalizeFilters();
        // Prevents invalid date range selection
        if (SalesDateFrom.HasValue && SalesDateTo.HasValue && SalesDateFrom.Value.Date > SalesDateTo.Value.Date)
        {
            ValidationMessage = "Date From cannot be later than Date To.";
            SalesReport = new SalesReportResult(Array.Empty<SalesReportRow>(), 0, 0, 0, 0, 0);
            return;
        }

        SalesReport = _membershipService.GetSalesReport(new SalesReportFilter(
            SalesDateFrom,
            SalesDateTo,
            SalesPaymentType,
            SalesMembershipTypeId,
            SalesPaymentMethod,
            SalesStatus,
            SalesSearchTerm));
    }

    // Generates receipt data for selected payment
    public IActionResult OnGetReceipt(int paymentId)
    {
        var receipt = _membershipService.GetReceipt(paymentId);
        return receipt is null
            ? NotFound(new { success = false, message = "The receipt could not be found." })
            : new JsonResult(new { success = true, receipt = ToReceipt(receipt) });
    }

    // Sets default report range to current month
    private void ApplyDefaultDateRange()
    {
        var currentMonth = ReportDateRangeDefaults.CurrentMonth(_clock.Today);
        SalesDateFrom ??= currentMonth.DateFrom;
        SalesDateTo ??= currentMonth.DateTo;
    }

    // Validates and cleans selected report filters
    private void NormalizeFilters()
    {
        SalesSearchTerm = SalesSearchTerm?.Trim() ?? string.Empty;
        if (!string.IsNullOrWhiteSpace(SalesPaymentType) && !AllowedPaymentTypes.Contains(SalesPaymentType, StringComparer.OrdinalIgnoreCase))
        {
            SalesPaymentType = string.Empty;
            ValidationMessage = "Invalid payment type filter was ignored.";
        }
        if (!string.IsNullOrWhiteSpace(SalesPaymentMethod) && !AllowedPaymentMethods.Contains(SalesPaymentMethod, StringComparer.OrdinalIgnoreCase))
        {
            SalesPaymentMethod = string.Empty;
            ValidationMessage = "Invalid payment method filter was ignored.";
        }
        if (!string.IsNullOrWhiteSpace(SalesStatus) && !AllowedStatuses.Contains(SalesStatus, StringComparer.OrdinalIgnoreCase))
        {
            SalesStatus = string.Empty;
            ValidationMessage = "Invalid status filter was ignored.";
        }
        if (SalesMembershipTypeId.HasValue && !MembershipTypes.Any(item => item.Id == SalesMembershipTypeId.Value))
        {
            SalesMembershipTypeId = null;
            ValidationMessage = "Invalid membership plan filter was ignored.";
        }
    }

    // Converts receipt information into a format used by the frontend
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
