using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RMJHR_Gym_Management_System.Services;

namespace RMJHR_Gym_Management_System.Pages.Reports;

public class InventoryModel : PageModel
{
    private readonly IStockReportService _stockReportService;

    public InventoryModel(IStockReportService stockReportService) => _stockReportService = stockReportService;

    [BindProperty(SupportsGet = true)]
    public string InventorySearchTerm { get; set; } = string.Empty;

    [BindProperty(SupportsGet = true)]
    public DateTime? ReportDate { get; set; }

    public DateTime LocalToday => DateTime.Today;
    public string ValidationMessage { get; private set; } = string.Empty;

    public InventoryReportResult InventoryReport { get; private set; } = new(
        new InventoryReportSummary(0, 0, 0, 0, 0, 0),
        Array.Empty<InventoryReportItemRow>(),
        Array.Empty<InventoryReportMovementRow>(),
        Array.Empty<StockReportInventoryOption>(),
        DateTime.Today,
        string.Empty,
        Array.Empty<InventoryDailyReportRow>());

    public async Task OnGet()
    {
        ReportDate ??= LocalToday;
        InventoryReport = await _stockReportService.GetInventoryReportAsync(new InventoryReportFilter
        {
            ReportDate = ReportDate,
            SearchTerm = InventorySearchTerm
        });
        ValidationMessage = InventoryReport.ValidationMessage;
    }
}
