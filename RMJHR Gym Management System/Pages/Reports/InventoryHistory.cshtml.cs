using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RMJHR_Gym_Management_System.Services;

namespace RMJHR_Gym_Management_System.Pages.Reports;

public class InventoryHistoryModel : PageModel
{
    private readonly IStockReportService _stockReportService;
    private readonly IAppDateTimeProvider _clock;

    public InventoryHistoryModel(IStockReportService stockReportService, IAppDateTimeProvider clock)
    {
        _stockReportService = stockReportService;
        _clock = clock;
    }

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

    public StockReportInventoryOption? Equipment { get; private set; }
    public DateTime LocalToday => _clock.Today;
    public string ValidationMessage { get; private set; } = string.Empty;
    public InventoryDailyReportRow? DailyReport => BuildRangeReport();

    public InventoryReportResult InventoryReport { get; private set; } = new(
        new InventoryReportSummary(0, 0, 0, 0, 0, 0),
        Array.Empty<InventoryReportItemRow>(),
        Array.Empty<InventoryReportMovementRow>(),
        Array.Empty<StockReportInventoryOption>(),
        DateTime.MinValue,
        string.Empty,
        Array.Empty<InventoryDailyReportRow>());

    public async Task<IActionResult> OnGet()
    {
        var options = await _stockReportService.GetInventoryOptionsAsync();
        Equipment = options.FirstOrDefault(item => item.EquipmentId.Equals(EquipmentId?.Trim() ?? string.Empty, StringComparison.OrdinalIgnoreCase));
        if (Equipment is null)
            return NotFound();

        ApplyDefaultDateRange();
        InventorySearchTerm = InventorySearchTerm?.Trim() ?? string.Empty;
        if (DateFrom.HasValue && DateTo.HasValue && DateFrom.Value.Date > DateTo.Value.Date)
        {
            ValidationMessage = "Date From cannot be later than Date To.";
            return Page();
        }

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

    private InventoryDailyReportRow? BuildRangeReport()
    {
        if (!InventoryReport.DailyRows.Any()) return null;

        var orderedRows = InventoryReport.DailyRows
            .OrderBy(item => item.ReportDate)
            .ToList();
        var first = orderedRows.First();
        var last = orderedRows.Last();

        return new InventoryDailyReportRow(
            first.ReportDate,
            first.InventoryId,
            first.EquipmentId,
            first.EquipmentName,
            first.Description,
            first.PreviousQuantity,
            orderedRows.Sum(item => item.StockIn),
            orderedRows.Sum(item => item.StockOut),
            orderedRows.Sum(item => item.Adjustment),
            last.EndingQuantity);
    }
}
