using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RJHMR_Gym_Management_System.Services;

namespace RJHMR_Gym_Management_System.Pages.Reports;

public class IndexModel : PageModel
{
    private readonly IStockReportService _stockReportService;
    private readonly IAttendanceService _attendanceService;
    private readonly IMembershipService _membershipService;

    public IndexModel(IStockReportService stockReportService, IAttendanceService attendanceService, IMembershipService membershipService)
    {
        _stockReportService = stockReportService;
        _attendanceService = attendanceService;
        _membershipService = membershipService;
    }

    [BindProperty(SupportsGet = true)]
    public DateTime? DeliveryDate { get; set; }

    [BindProperty(SupportsGet = true)]
    public string SearchTerm { get; set; } = string.Empty;

    [BindProperty(SupportsGet = true)]
    public string TransactionType { get; set; } = string.Empty;

    [BindProperty(SupportsGet = true)]
    public int PageIndex { get; set; } = 1;

    [BindProperty(SupportsGet = true)]
    public DateTime AttendanceDate { get; set; } = DateTime.Today;

    [BindProperty(SupportsGet = true)]
    public string AttendanceSearchTerm { get; set; } = string.Empty;

    [BindProperty(SupportsGet = true)]
    public string AttendanceType { get; set; } = string.Empty;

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

    [BindProperty(SupportsGet = true)]
    public DateTime? InventoryDateFrom { get; set; }

    [BindProperty(SupportsGet = true)]
    public DateTime? InventoryDateTo { get; set; }

    [BindProperty(SupportsGet = true)]
    public string InventoryItemId { get; set; } = string.Empty;

    [BindProperty(SupportsGet = true)]
    public string InventoryTransactionType { get; set; } = string.Empty;

    [BindProperty(SupportsGet = true)]
    public string InventoryStockStatus { get; set; } = string.Empty;

    [BindProperty(SupportsGet = true)]
    public string InventorySearchTerm { get; set; } = string.Empty;

    public int PageSize { get; } = 10;
    public StockReportResult Report { get; private set; } = new(Array.Empty<StockReportDeliverySummary>(), 0, 1, 10);
    public AttendanceReportResult AttendanceReport { get; private set; } = new(DateTime.Today, 0, 0, 0, Array.Empty<AttendanceReportRow>());
    public SalesReportResult SalesReport { get; private set; } = new(Array.Empty<SalesReportRow>(), 0, 0, 0, 0, 0);
    public InventoryReportResult InventoryReport { get; private set; } = new(
        new InventoryReportSummary(0, 0, 0, 0, 0, 0),
        Array.Empty<InventoryReportItemRow>(),
        Array.Empty<InventoryReportMovementRow>(),
        Array.Empty<StockReportInventoryOption>());
    public IReadOnlyList<MembershipTypeSummary> MembershipTypes { get; private set; } = Array.Empty<MembershipTypeSummary>();

    public async Task OnGet() => await LoadReportAsync();

    public async Task<IActionResult> OnGetDeliveryDetails(string deliveryReference, string transactionType, DateTime? asOfDate)
    {
        var details = await _stockReportService.GetDeliveryDetailsAsync(deliveryReference, transactionType, asOfDate);
        return details is null
            ? NotFound(new { success = false, message = "The selected delivery could not be found." })
            : new JsonResult(new { success = true, delivery = details });
    }

    public IActionResult OnGetReceipt(int paymentId)
    {
        var receipt = _membershipService.GetReceipt(paymentId);
        return receipt is null
            ? NotFound(new { success = false, message = "The receipt could not be found." })
            : new JsonResult(new { success = true, receipt = ToReceipt(receipt) });
    }

    private async Task LoadReportAsync()
    {
        Report = await _stockReportService.GetDeliveriesAsync(new StockReportFilter
        {
            DeliveryDate = DeliveryDate,
            SearchTerm = SearchTerm,
            TransactionType = TransactionType,
            PageIndex = PageIndex,
            PageSize = PageSize
        });
        PageIndex = Report.PageIndex;
        AttendanceReport = _attendanceService.GetReport(AttendanceDate, AttendanceSearchTerm, AttendanceType);
        MembershipTypes = _membershipService.GetActiveMembershipTypes();
        SalesReport = _membershipService.GetSalesReport(new SalesReportFilter(
            SalesDateFrom,
            SalesDateTo,
            SalesPaymentType,
            SalesMembershipTypeId,
            SalesPaymentMethod,
            SalesStatus,
            SalesSearchTerm));
        InventoryReport = await _stockReportService.GetInventoryReportAsync(new InventoryReportFilter
        {
            DateFrom = InventoryDateFrom,
            DateTo = InventoryDateTo,
            InventoryItemId = InventoryItemId,
            TransactionType = InventoryTransactionType,
            StockStatus = InventoryStockStatus,
            SearchTerm = InventorySearchTerm
        });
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
}
