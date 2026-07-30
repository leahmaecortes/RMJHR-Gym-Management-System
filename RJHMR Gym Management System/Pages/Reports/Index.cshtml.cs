using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RJHMR_Gym_Management_System.Services;

namespace RJHMR_Gym_Management_System.Pages.Reports;

public class IndexModel : PageModel
{
    private readonly IStockReportService _stockReportService;

    public IndexModel(IStockReportService stockReportService) => _stockReportService = stockReportService;

    [BindProperty(SupportsGet = true)]
    public DateTime? DeliveryDate { get; set; }

    [BindProperty(SupportsGet = true)]
    public string SearchTerm { get; set; } = string.Empty;

    [BindProperty(SupportsGet = true)]
    public string TransactionType { get; set; } = string.Empty;

    [BindProperty(SupportsGet = true)]
    public int PageIndex { get; set; } = 1;

    public int PageSize { get; } = 10;
    public StockReportResult Report { get; private set; } = new(Array.Empty<StockReportDeliverySummary>(), 0, 1, 10);

    public async Task OnGet() => await LoadReportAsync();

    public async Task<IActionResult> OnGetDeliveryDetails(string deliveryReference, string transactionType, DateTime? asOfDate)
    {
        var details = await _stockReportService.GetDeliveryDetailsAsync(deliveryReference, transactionType, asOfDate);
        return details is null
            ? NotFound(new { success = false, message = "The selected delivery could not be found." })
            : new JsonResult(new { success = true, delivery = details });
    }

    private async Task LoadReportAsync()
    {
        Report = await _stockReportService.GetDeliveriesAsync(new StockReportFilter
        {
            DeliveryDate = DeliveryDate,
            SearchTerm = SearchTerm,
            TransactionType = TransactionType,
            PageIndex = PageIndex,
            PageSize = PageSize
        });
        PageIndex = Report.PageIndex;
    }
}
