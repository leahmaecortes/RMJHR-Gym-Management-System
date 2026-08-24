using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using RMJHR_Gym_Management_System.Services;

namespace RMJHR_Gym_Management_System.Pages.Reports;

// Handles stock-in report display, filtering, and receipt generation
public class StockModel : PageModel
{
    // Identifies stock-in transactions for the report
    private const string StockInTransactionType = "Stock In";
    private readonly IStockReportService _stockReportService;
    private readonly IAppDateTimeProvider _clock;

    // Injects stock report service and date provider
    public StockModel(IStockReportService stockReportService, IAppDateTimeProvider clock)
    {
        _stockReportService = stockReportService;
        _clock = clock;
    }

    // Report filter inputs
    [BindProperty(SupportsGet = true)]
    public DateTime? DateFrom { get; set; }

    [BindProperty(SupportsGet = true)]
    public DateTime? DateTo { get; set; }

    [BindProperty(SupportsGet = true)]
    public string SearchTerm { get; set; } = string.Empty;

    // Controls report pagination
    [BindProperty(SupportsGet = true)]
    public int PageIndex { get; set; } = 1;

    public int PageSize { get; } = 10;
    public DateTime LocalToday => _clock.Today;

    // Stores generated stock report data
    public StockReportResult StockReport { get; private set; } = new(Array.Empty<StockReportDeliverySummary>(), 0, 1, 10);
    public string ValidationMessage { get; private set; } = string.Empty;

    // Loads stock-in report based on selected filters
    public async Task OnGet()
    {
        SearchTerm = SearchTerm?.Trim() ?? string.Empty;
        ApplyDefaultDateRange();
        // Prevents invalid date range selection
        if (DateFrom.HasValue && DateTo.HasValue && DateFrom.Value.Date > DateTo.Value.Date)
        {
            ValidationMessage = "Date From cannot be later than Date To.";
            StockReport = new StockReportResult(Array.Empty<StockReportDeliverySummary>(), 0, 1, PageSize);
            return;
        }
        // Retrieves stock-in records from the report service
        StockReport = await _stockReportService.GetDeliveriesAsync(new StockReportFilter
        {
            DateFrom = DateFrom,
            DateTo = DateTo,
            SearchTerm = SearchTerm,
            TransactionType = StockInTransactionType,
            PageIndex = PageIndex,
            PageSize = PageSize
        });
    }

    // Generates stock-in receipt details for display
    public async Task<IActionResult> OnGetReceipt(string stockNumber)
    {
        var details = await _stockReportService.GetDeliveryDetailsAsync(stockNumber, StockInTransactionType);
        if (details is null) return NotFound("The selected stock-in transaction could not be found.");

        return new PartialViewResult
        {
            ViewName = "_StockInSummaryReceipt",
            ViewData = new ViewDataDictionary<StockReportDeliveryDetails>(ViewData, details)
        };
    }

    // Sets default report range to the current month
    private void ApplyDefaultDateRange()
    {
        var currentMonth = ReportDateRangeDefaults.CurrentMonth(_clock.Today);
        DateFrom ??= currentMonth.DateFrom;
        DateTo ??= currentMonth.DateTo;
    }
}
