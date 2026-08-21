using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RMJHR_Gym_Management_System.Services;

namespace RMJHR_Gym_Management_System.Pages.Reports;

public class InventoryModel : PageModel
{
    private readonly IStockReportService _stockReportService;
    private readonly IAppDateTimeProvider _clock;

    public InventoryModel(IStockReportService stockReportService, IAppDateTimeProvider clock)
    {
        _stockReportService = stockReportService;
        _clock = clock;
    }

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

    public InventoryReportResult InventoryReport { get; private set; } = new(
        new InventoryReportSummary(0, 0, 0, 0, 0, 0),
        Array.Empty<InventoryReportItemRow>(),
        Array.Empty<InventoryReportMovementRow>(),
        Array.Empty<StockReportInventoryOption>(),
        DateTime.MinValue,
        string.Empty,
        Array.Empty<InventoryDailyReportRow>());

    public async Task OnGet()
    {
        ApplyDefaultDateRange();
        InventorySearchTerm = InventorySearchTerm?.Trim() ?? string.Empty;
        if (DateFrom.HasValue && DateTo.HasValue && DateFrom.Value.Date > DateTo.Value.Date)
        {
            ValidationMessage = "Date From cannot be later than Date To.";
            return;
        }

        InventoryReport = await _stockReportService.GetInventoryReportAsync(new InventoryReportFilter
        {
            DateFrom = DateFrom,
            DateTo = DateTo,
            SearchTerm = InventorySearchTerm
        });
        ValidationMessage = InventoryReport.ValidationMessage;
    }

    private void ApplyDefaultDateRange()
    {
        if (ReportDate.HasValue)
        {
            DateFrom ??= ReportDate.Value.Date;
            DateTo ??= ReportDate.Value.Date;
            return;
        }

        var currentMonth = ReportDateRangeDefaults.CurrentMonth(_clock.Today);
        DateFrom ??= currentMonth.DateFrom;
        DateTo ??= currentMonth.DateTo;
    }
}
