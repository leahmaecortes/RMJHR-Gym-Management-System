using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RMJHR_Gym_Management_System.Services;

namespace RMJHR_Gym_Management_System.Pages.Reports;

public class SalesModel : PageModel
{
    private readonly IMembershipService _membershipService;

    public SalesModel(IMembershipService membershipService) => _membershipService = membershipService;

    [BindProperty(SupportsGet = true)]
    public DateTime? SalesDateFrom { get; set; } = DateTime.Today;

    [BindProperty(SupportsGet = true)]
    public DateTime? SalesDateTo { get; set; } = DateTime.Today;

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

    public SalesReportResult SalesReport { get; private set; } = new(Array.Empty<SalesReportRow>(), 0, 0, 0, 0, 0);
    public IReadOnlyList<MembershipTypeSummary> MembershipTypes { get; private set; } = Array.Empty<MembershipTypeSummary>();

    public void OnGet()
    {
        MembershipTypes = _membershipService.GetActiveMembershipTypes();
        SalesReport = _membershipService.GetSalesReport(new SalesReportFilter(
            SalesDateFrom,
            SalesDateTo,
            SalesPaymentType,
            SalesMembershipTypeId,
            SalesPaymentMethod,
            SalesStatus,
            SalesSearchTerm));
    }

    public IActionResult OnGetReceipt(int paymentId)
    {
        var receipt = _membershipService.GetReceipt(paymentId);
        return receipt is null
            ? NotFound(new { success = false, message = "The receipt could not be found." })
            : new JsonResult(new { success = true, receipt = ToReceipt(receipt) });
    }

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
