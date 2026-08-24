using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RMJHR_Gym_Management_System.Services;

namespace RMJHR_Gym_Management_System.Pages.Reports;

// Handles inventory history report display and filtering
public class InventoryHistoryModel : PageModel
{
    private readonly IStockReportService _stockReportService;
    private readonly IAppDateTimeProvider _clock;

    // Injects inventory report service and date provider
    public InventoryHistoryModel(IStockReportService stockReportService, IAppDateTimeProvider clock)
    {
        _stockReportService = stockReportService;
        _clock = clock;
    }

    // Selected equipment and report filters
    [BindProperty(SupportsGet = true)]
    public string EquipmentId { get; set; } = string.Empty;

    [BindProperty(SupportsGet = true)]
    public DateTime? DateFrom { get; set; }

    [BindProperty(SupportsGet = true)]
    public DateTime? DateTo { get; set; }

    [BindProperty(SupportsGet = true)]
    public DateTime? ReportDate { get; set; }

    [BindProperty(SupportsGet = true)]
    public string InventorySearchTerm { get; set; } = string.Empty;

    // Stores the selected equipment information
    public StockReportInventoryOption? Equipment { get; private set; }
    public DateTime LocalToday => _clock.Today;
    public string ValidationMessage { get; private set; } = string.Empty;

    // Returns the latest daily inventory report for display
    public IReadOnlyList<InventoryDailyReportRow> DailyReports => InventoryReport.DailyRows
        .OrderByDescending(item => item.ReportDate)
        .Take(1)
        .OrderBy(item => item.ReportDate)
        .ToList();
    public InventoryDailyReportRow? EndingReport => DailyReports.LastOrDefault();

    // Stores generated inventory history report data
    public InventoryReportResult InventoryReport { get; private set; } = new(
        new InventoryReportSummary(0, 0, 0, 0, 0, 0),
        Array.Empty<InventoryReportItemRow>(),
        Array.Empty<InventoryReportMovementRow>(),
        Array.Empty<StockReportInventoryOption>(),
        DateTime.MinValue,
        string.Empty,
        Array.Empty<InventoryDailyReportRow>());

    // Loads inventory history based on selected equipment and filters
    public async Task<IActionResult> OnGet()
    {
        // Retrieves available equipment options
        var options = await _stockReportService.GetInventoryOptionsAsync();
        Equipment = options.FirstOrDefault(item => item.EquipmentId.Equals(EquipmentId?.Trim() ?? string.Empty, StringComparison.OrdinalIgnoreCase));

        // Returns error when selected equipment does not exist
        if (Equipment is null)
            return NotFound();

        ApplyDefaultDateRange();
        InventorySearchTerm = InventorySearchTerm?.Trim() ?? string.Empty;
        // Prevents invalid date range selection
        if (DateFrom.HasValue && DateTo.HasValue && DateFrom.Value.Date > DateTo.Value.Date)
        {
            ValidationMessage = "Date From cannot be later than Date To.";
            return Page();
        }

        // Retrieves inventory history report from service
        InventoryReport = await _stockReportService.GetInventoryReportAsync(new InventoryReportFilter
        {
            DateFrom = DateFrom,
            DateTo = DateTo,
            InventoryItemId = Equipment.InventoryItemId,
            SearchTerm = InventorySearchTerm
        });
        ValidationMessage = InventoryReport.ValidationMessage;

        return Page();
    }

    // Sets default report range when no date is selected
    private void ApplyDefaultDateRange()
    {
        // Uses selected date for a single-day report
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
