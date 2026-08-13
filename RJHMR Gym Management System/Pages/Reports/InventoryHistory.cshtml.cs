using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RMJHR_Gym_Management_System.Services;

namespace RMJHR_Gym_Management_System.Pages.Reports;

public class InventoryHistoryModel : PageModel
{
    private readonly IStockReportService _stockReportService;

    public InventoryHistoryModel(IStockReportService stockReportService) => _stockReportService = stockReportService;

    [BindProperty(SupportsGet = true)]
    public string EquipmentId { get; set; } = string.Empty;

    [BindProperty(SupportsGet = true)]
    public DateTime? DateFrom { get; set; }

    [BindProperty(SupportsGet = true)]
    public DateTime? DateTo { get; set; }

    [BindProperty(SupportsGet = true)]
    public string TransactionType { get; set; } = string.Empty;

    public StockReportInventoryOption? Equipment { get; private set; }

    public InventoryReportResult InventoryReport { get; private set; } = new(
        new InventoryReportSummary(0, 0, 0, 0, 0, 0),
        Array.Empty<InventoryReportItemRow>(),
        Array.Empty<InventoryReportMovementRow>(),
        Array.Empty<StockReportInventoryOption>());

    public async Task<IActionResult> OnGet()
    {
        var options = await _stockReportService.GetInventoryOptionsAsync();
        Equipment = options.FirstOrDefault(item => item.EquipmentId.Equals(EquipmentId?.Trim() ?? string.Empty, StringComparison.OrdinalIgnoreCase));
        if (Equipment is null)
            return NotFound();

        InventoryReport = await _stockReportService.GetInventoryReportAsync(new InventoryReportFilter
        {
            DateFrom = DateFrom,
            DateTo = DateTo,
            InventoryItemId = Equipment.InventoryItemId,
            TransactionType = TransactionType
        });

        return Page();
    }
}
