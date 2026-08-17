using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using RMJHR_Gym_Management_System.Services;

namespace RMJHR_Gym_Management_System.Pages.Reports;

public class StockModel : PageModel
{
    private const string StockInTransactionType = "Stock In";
    private readonly IStockReportService _stockReportService;
    private readonly IAppDateTimeProvider _clock;

    public StockModel(IStockReportService stockReportService, IAppDateTimeProvider clock)
    {
        _stockReportService = stockReportService;
        _clock = clock;
    }

    [BindProperty(SupportsGet = true)]
    public DateTime? DateFrom { get; set; }

    [BindProperty(SupportsGet = true)]
    public DateTime? DateTo { get; set; }

    [BindProperty(SupportsGet = true)]
    public string SearchTerm { get; set; } = string.Empty;

    [BindProperty(SupportsGet = true)]
    public int PageIndex { get; set; } = 1;

    public int PageSize { get; } = 10;
    public DateTime LocalToday => _clock.Today;
    public StockReportResult StockReport { get; private set; } = new(Array.Empty<StockReportDeliverySummary>(), 0, 1, 10);
    public string ValidationMessage { get; private set; } = string.Empty;

    public async Task OnGet()
    {
        SearchTerm = SearchTerm?.Trim() ?? string.Empty;
        if ((DateFrom.HasValue && DateFrom.Value.Date > LocalToday) || (DateTo.HasValue && DateTo.Value.Date > LocalToday))
        {
            ValidationMessage = "Future dates are not available in the stock report.";
            StockReport = new StockReportResult(Array.Empty<StockReportDeliverySummary>(), 0, 1, PageSize);
            return;
        }
        if (DateFrom.HasValue && DateTo.HasValue && DateFrom.Value.Date > DateTo.Value.Date)
        {
            ValidationMessage = "Date From cannot be later than Date To.";
            StockReport = new StockReportResult(Array.Empty<StockReportDeliverySummary>(), 0, 1, PageSize);
            return;
        }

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
}
