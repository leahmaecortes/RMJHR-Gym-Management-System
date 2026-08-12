using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RJHMR_Gym_Management_System.Services;

namespace RJHMR_Gym_Management_System.Pages.Reports;

public class InventoryModel : PageModel
{
    private readonly IStockReportService _stockReportService;

    public InventoryModel(IStockReportService stockReportService) => _stockReportService = stockReportService;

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

    public InventoryReportResult InventoryReport { get; private set; } = new(
        new InventoryReportSummary(0, 0, 0, 0, 0, 0),
        Array.Empty<InventoryReportItemRow>(),
        Array.Empty<InventoryReportMovementRow>(),
        Array.Empty<StockReportInventoryOption>());

    public async Task OnGet()
    {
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

    public async Task<IActionResult> OnGetDeliveryDetails(string deliveryReference, string transactionType, DateTime? asOfDate)
    {
        var details = await _stockReportService.GetDeliveryDetailsAsync(deliveryReference, transactionType, asOfDate);
        return details is null
            ? NotFound(new { success = false, message = "The selected delivery could not be found." })
            : new JsonResult(new { success = true, delivery = details });
    }
}
