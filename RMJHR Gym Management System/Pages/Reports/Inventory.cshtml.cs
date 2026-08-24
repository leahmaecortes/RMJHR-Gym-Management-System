using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RMJHR_Gym_Management_System.Services;

namespace RMJHR_Gym_Management_System.Pages.Reports;

// Handles inventory report display and filtering logic
public class InventoryModel : PageModel
{
    private readonly IStockReportService _stockReportService;
    private readonly IAppDateTimeProvider _clock;

    // Injects inventory report service and date provider
    public InventoryModel(IStockReportService stockReportService, IAppDateTimeProvider clock)
    {
        _stockReportService = stockReportService;
        _clock = clock;
    }

    // Inventory report filter inputs
    [BindProperty(SupportsGet = true)]
    public string InventorySearchTerm { get; set; } = string.Empty;

    [BindProperty(SupportsGet = true)]
    public DateTime? DateFrom { get; set; }

    [BindProperty(SupportsGet = true)]
    public DateTime? DateTo { get; set; }

    [BindProperty(SupportsGet = true)]
    public DateTime? ReportDate { get; set; }

    public DateTime LocalToday => _clock.Today;
    public string ValidationMessage { get; private set; } = string.Empty;

    // Stores generated inventory report data for display
    public InventoryReportResult InventoryReport { get; private set; } = new(
        new InventoryReportSummary(0, 0, 0, 0, 0, 0),
        Array.Empty<InventoryReportItemRow>(),
        Array.Empty<InventoryReportMovementRow>(),
        Array.Empty<StockReportInventoryOption>(),
        DateTime.MinValue,
        string.Empty,
        Array.Empty<InventoryDailyReportRow>());

    // Loads inventory report based on selected filters
    public async Task OnGet()
    {
        ApplyDefaultDateRange();
        InventorySearchTerm = InventorySearchTerm?.Trim() ?? string.Empty;
        // Prevents invalid date range selection
        if (DateFrom.HasValue && DateTo.HasValue && DateFrom.Value.Date > DateTo.Value.Date)
        {
            ValidationMessage = "Date From cannot be later than Date To.";
            return;
        }

        // Retrieves inventory report data from service
        InventoryReport = await _stockReportService.GetInventoryReportAsync(new InventoryReportFilter
        {
            DateFrom = DateFrom,
            DateTo = DateTo,
            SearchTerm = InventorySearchTerm
        });
        ValidationMessage = InventoryReport.ValidationMessage;
    }

    // Sets default reporting dates when no filter is provided
    private void ApplyDefaultDateRange()
    {
        // Uses selected report date as a single-day report
        if (ReportDate.HasValue)
        {
            DateFrom ??= ReportDate.Value.Date;
            DateTo ??= ReportDate.Value.Date;
            return;
        }

        // Defaults to the current month range
        var currentMonth = ReportDateRangeDefaults.CurrentMonth(_clock.Today);
        DateFrom ??= currentMonth.DateFrom;
        DateTo ??= currentMonth.DateTo;
    }
}
