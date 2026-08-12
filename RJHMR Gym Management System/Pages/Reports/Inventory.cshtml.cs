using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RJHMR_Gym_Management_System.Services;

namespace RJHMR_Gym_Management_System.Pages.Reports;

public class InventoryModel : PageModel
{
    private readonly IStockReportService _stockReportService;

    public InventoryModel(IStockReportService stockReportService) => _stockReportService = stockReportService;

    [BindProperty(SupportsGet = true)]
    public string InventorySearchTerm { get; set; } = string.Empty;

    public InventoryReportResult InventoryReport { get; private set; } = new(
        new InventoryReportSummary(0, 0, 0, 0, 0, 0),
        Array.Empty<InventoryReportItemRow>(),
        Array.Empty<InventoryReportMovementRow>(),
        Array.Empty<StockReportInventoryOption>());

    public async Task OnGet()
    {
        InventoryReport = await _stockReportService.GetInventoryReportAsync(new InventoryReportFilter
        {
            SearchTerm = InventorySearchTerm
        });
    }
}
