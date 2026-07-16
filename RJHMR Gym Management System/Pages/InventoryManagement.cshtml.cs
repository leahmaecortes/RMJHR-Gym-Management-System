using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RJHMR_Gym_Management_System.Models;
using RJHMR_Gym_Management_System.Services;
using InventoryItemModel = RJHMR_Gym_Management_System.Models.InventoryItem;

namespace RJHMR_Gym_Management_System.Pages;

public class InventoryManagementModel : PageModel
{
    private readonly IEquipmentService _equipmentService;
    private readonly IInventoryService _inventoryService;

    public InventoryManagementModel(IEquipmentService equipmentService, IInventoryService inventoryService)
    {
        _equipmentService = equipmentService;
        _inventoryService = inventoryService;
    }

    [BindProperty(SupportsGet = true)]
    public string SearchTerm { get; set; } = string.Empty;

    [BindProperty(SupportsGet = true)]
    public string StatusFilter { get; set; } = "All";

    [BindProperty(SupportsGet = true)]
    public string SortField { get; set; } = "name";

    [BindProperty(SupportsGet = true)]
    public string SortDirection { get; set; } = "asc";

    [BindProperty(SupportsGet = true)]
    public int PageIndex { get; set; } = 1;

    public int PageSize { get; } = 6;

    [BindProperty]
    public InventoryItemForm NewItem { get; set; } = new();

    [BindProperty]
    public InventoryEditForm SelectedItem { get; set; } = new();

    [BindProperty]
    public InventoryStockInForm StockIn { get; set; } = new();

    [BindProperty]
    public InventoryStockOutForm StockOut { get; set; } = new();

    [BindProperty]
    public InventoryAdjustmentForm Adjustment { get; set; } = new();

    public List<InventoryItemModel> InventoryList { get; private set; } = new();
    public List<InventoryItemModel> InventoryOptions { get; private set; } = new();
    public List<InventoryTransaction> RecentActivity { get; private set; } = new();
    public List<Equipment> EquipmentOptions { get; private set; } = new();

    public int TotalInventoryItems { get; private set; }
    public int LowStockCount { get; private set; }
    public int OutOfStockCount { get; private set; }
    public int TotalMatchingItems { get; private set; }
    public int TotalPages { get; private set; } = 1;

    public bool CanManageInventory => CanManageAccess();
    public bool CanViewReports => CanViewReportAccess();

    public void OnGet() => ResolvePageState();

    public JsonResult OnGetEquipmentOptions() => new(_inventoryService.GetEquipmentOptions().Select(equipment => new
    {
        id = equipment.EquipmentId,
        name = equipment.EquipmentName
    }));

    public IActionResult OnPostAddItem()
    {
        if (!CanManageAccess()) return Forbid();
        RemoveUnrelatedModelStateErrors("NewItem");
        var isAjax = IsAjaxRequest();
        if (!ModelState.IsValid) return InvalidSubmission("addItem", isAjax);

        var result = _inventoryService.Add(NewItem, User.Identity?.Name);
        if (!result.Success)
        {
            ModelState.AddModelError(string.Empty, result.Message);
            return InvalidSubmission("addItem", isAjax);
        }

        if (isAjax)
            return new JsonResult(new { success = true, item = ToItemDetails(result.Item), statistics = GetStatistics() });

        TempData["ToastMessage"] = result.Message;
        return RedirectToPage();
    }

    public IActionResult OnPostUpdateItem()
    {
        if (!CanManageAccess()) return Forbid();
        RemoveUnrelatedModelStateErrors("SelectedItem");
        if (!ModelState.IsValid)
        {
            ViewData["OpenModal"] = "editItem";
            ResolvePageState();
            return Page();
        }

        var result = _inventoryService.Update(SelectedItem, User.Identity?.Name);
        if (!result.Success)
        {
            ModelState.AddModelError(string.Empty, result.Message);
            ViewData["OpenModal"] = "editItem";
            ResolvePageState();
            return Page();
        }

        TempData["ToastMessage"] = result.Message;
        return RedirectToPage();
    }

    public IActionResult OnPostDeleteItem(string id)
    {
        if (!CanManageAccess()) return Forbid();
        var result = _inventoryService.Archive(id, User.Identity?.Name);
        TempData["ToastMessage"] = result.Message;
        return RedirectToPage();
    }

    public IActionResult OnPostStockIn()
    {
        if (!CanManageAccess()) return Forbid();
        RemoveUnrelatedModelStateErrors("StockIn");
        if (!ModelState.IsValid)
        {
            ViewData["OpenModal"] = "stockIn";
            ResolvePageState();
            return Page();
        }

        var result = _inventoryService.StockIn(StockIn, User.Identity?.Name);
        if (!result.Success)
        {
            ModelState.AddModelError("StockIn.QuantityAdded", result.Message);
            ViewData["OpenModal"] = "stockIn";
            ResolvePageState();
            return Page();
        }

        TempData["ToastMessage"] = result.Message;
        return RedirectToPage();
    }

    public IActionResult OnPostStockOut()
    {
        if (!CanManageAccess()) return Forbid();
        RemoveUnrelatedModelStateErrors("StockOut");
        if (!ModelState.IsValid)
        {
            ViewData["OpenModal"] = "stockOut";
            ResolvePageState();
            return Page();
        }

        var result = _inventoryService.StockOut(StockOut, User.Identity?.Name);
        if (!result.Success)
        {
            ModelState.AddModelError("StockOut.QuantityRemoved", result.Message);
            ViewData["OpenModal"] = "stockOut";
            ResolvePageState();
            return Page();
        }

        TempData["ToastMessage"] = result.Message;
        return RedirectToPage();
    }

    public IActionResult OnPostAdjustStock()
    {
        if (!CanManageAccess()) return Forbid();
        RemoveUnrelatedModelStateErrors("Adjustment");
        if (!ModelState.IsValid)
        {
            ViewData["OpenModal"] = "adjustStock";
            ResolvePageState();
            return Page();
        }

        var result = _inventoryService.Adjust(Adjustment, User.Identity?.Name);
        if (!result.Success)
        {
            ModelState.AddModelError("Adjustment.NewQuantity", result.Message);
            ViewData["OpenModal"] = "adjustStock";
            ResolvePageState();
            return Page();
        }

        TempData["ToastMessage"] = result.Message;
        return RedirectToPage();
    }

    public JsonResult OnGetItemDetails(string id) => new(ToItemDetails(_inventoryService.GetById(id)));

    public IActionResult OnGetExportReport(string type)
    {
        if (!CanViewReportAccess()) return Forbid();

        var items = GetInventorySnapshot();
        var csv = type switch
        {
            "low-stock" => BuildInventoryCsv("Low Stock Report", items.Where(item => item.Status == "Low Stock")),
            "out-of-stock" => BuildInventoryCsv("Out of Stock Report", items.Where(item => item.Status == "Out of Stock")),
            "movements" => BuildTransactionCsv(),
            "summary" => BuildSummaryCsv(items),
            _ => BuildInventoryCsv("Current Inventory Report", items)
        };

        return File(Encoding.UTF8.GetBytes("\uFEFF" + csv), "text/csv", $"inventory-{type}.csv");
    }

    private void ResolvePageState()
    {
        EquipmentOptions = _inventoryService.GetEquipmentOptions().ToList();
        var allItems = GetInventorySnapshot();
        InventoryOptions = allItems;
        TotalInventoryItems = allItems.Count;
        LowStockCount = allItems.Count(item => item.Status == "Low Stock");
        OutOfStockCount = allItems.Count(item => item.Status == "Out of Stock");

        var filtered = ApplyListingFilters(allItems);
        TotalMatchingItems = filtered.Count;
        TotalPages = Math.Max(1, (int)Math.Ceiling(TotalMatchingItems / (double)PageSize));
        PageIndex = Math.Clamp(PageIndex <= 0 ? 1 : PageIndex, 1, TotalPages);
        InventoryList = filtered.Skip((PageIndex - 1) * PageSize).Take(PageSize).ToList();
        RecentActivity = _inventoryService.GetTransactions().Take(8).ToList();
    }

    private List<InventoryItemModel> GetInventorySnapshot() => _inventoryService.GetActiveItems().ToList();

    private List<InventoryItemModel> ApplyListingFilters(IEnumerable<InventoryItemModel> source)
    {
        var filtered = source;
        if (!string.IsNullOrWhiteSpace(SearchTerm))
        {
            var search = SearchTerm.Trim();
            filtered = filtered.Where(item => item.ItemName.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                                              item.Id.Contains(search, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(StatusFilter) && !StatusFilter.Equals("All", StringComparison.OrdinalIgnoreCase))
            filtered = filtered.Where(item => item.Status.Equals(StatusFilter, StringComparison.OrdinalIgnoreCase));

        return SortField.ToLowerInvariant() switch
        {
            "quantity" => (SortDirection.Equals("desc", StringComparison.OrdinalIgnoreCase) ? filtered.OrderByDescending(item => item.Quantity) : filtered.OrderBy(item => item.Quantity)).ToList(),
            "minimum" => (SortDirection.Equals("desc", StringComparison.OrdinalIgnoreCase) ? filtered.OrderByDescending(item => item.MinimumStockLevel) : filtered.OrderBy(item => item.MinimumStockLevel)).ToList(),
            _ => (SortDirection.Equals("desc", StringComparison.OrdinalIgnoreCase) ? filtered.OrderByDescending(item => item.ItemName) : filtered.OrderBy(item => item.ItemName)).ToList()
        };
    }

    private object GetStatistics()
    {
        var items = GetInventorySnapshot();
        return new
        {
            totalInventoryItems = items.Count,
            lowStockCount = items.Count(item => item.Status == "Low Stock"),
            outOfStockCount = items.Count(item => item.Status == "Out of Stock"),
            trackedQuantity = items.Sum(item => item.Quantity)
        };
    }

    private IActionResult InvalidSubmission(string modal, bool isAjax)
    {
        if (isAjax) return new JsonResult(new { success = false, errors = GetValidationErrors() });
        ViewData["OpenModal"] = modal;
        ResolvePageState();
        return Page();
    }

    private bool IsAjaxRequest() => Request.Headers["X-Requested-With"] == "XMLHttpRequest";

    private void RemoveUnrelatedModelStateErrors(string propertyPrefix)
    {
        foreach (var key in ModelState.Keys
                     .Where(key => !key.Equals(propertyPrefix, StringComparison.OrdinalIgnoreCase) &&
                                   !key.StartsWith(propertyPrefix + ".", StringComparison.OrdinalIgnoreCase))
                     .ToList())
            ModelState.Remove(key);
    }

    private Dictionary<string, string[]> GetValidationErrors() => ModelState
        .Where(entry => entry.Value?.Errors.Count > 0)
        .ToDictionary(entry => entry.Key, entry => entry.Value!.Errors
            .Select(error => string.IsNullOrWhiteSpace(error.ErrorMessage) ? "The value is invalid." : error.ErrorMessage)
            .ToArray());

    private static object ToItemDetails(InventoryItemModel? item)
    {
        if (item is null) return new { };
        return new
        {
            id = item.Id,
            equipmentId = item.EquipmentId,
            itemName = item.ItemName,
            quantity = item.Quantity,
            stockLevel = item.MinimumStockLevel,
            status = item.Status,
            equipmentStatus = item.Equipment?.Status ?? "Unknown",
            totalQuantity = item.Equipment?.TotalQuantity ?? item.Quantity,
            availableQuantity = item.Equipment?.AvailableQuantity ?? item.Quantity,
            underRepairQuantity = item.Equipment?.UnderRepairQuantity ?? 0,
            damagedQuantity = item.Equipment?.DamagedQuantity ?? 0
        };
    }

    private bool CanManageAccess() => User?.Identity?.IsAuthenticated != true || User.IsInRole("Admin") || User.IsInRole("Manager");
    private bool CanViewReportAccess() => User?.Identity?.IsAuthenticated != true || User.IsInRole("Admin") || User.IsInRole("Manager") || User.IsInRole("Supervisor") || User.IsInRole("Viewer");

    private string BuildInventoryCsv(string title, IEnumerable<InventoryItemModel> items)
    {
        var builder = new StringBuilder();
        builder.AppendLine(title);
        builder.AppendLine("Inventory ID,Equipment Name,Quantity,Stock Level,Stock Status,Equipment Status,Total Quantity,Available,Under Repair,Damaged");
        foreach (var item in items)
            builder.AppendLine(string.Join(",", Csv(item.Id), Csv(item.ItemName), item.Quantity, item.MinimumStockLevel, Csv(item.Status), Csv(item.Equipment?.Status ?? "Unknown"), item.Equipment?.TotalQuantity ?? item.Quantity, item.Equipment?.AvailableQuantity ?? item.Quantity, item.Equipment?.UnderRepairQuantity ?? 0, item.Equipment?.DamagedQuantity ?? 0));
        return builder.ToString();
    }

    private string BuildTransactionCsv()
    {
        var builder = new StringBuilder();
        builder.AppendLine("Inventory Stock Movement Report");
        builder.AppendLine("Date,Inventory ID,Equipment Name,Type,Quantity,User,Reference Number,Purpose,Issued To,Remarks,Balance After");
        foreach (var transaction in _inventoryService.GetTransactions())
            builder.AppendLine(string.Join(",", Csv(transaction.TransactionDate.ToString("yyyy-MM-dd HH:mm")), Csv(transaction.InventoryItemId), Csv(transaction.ItemName), Csv(transaction.Type), transaction.Quantity, Csv(transaction.UserName), Csv(transaction.ReferenceNumber), Csv(transaction.Purpose), Csv(transaction.IssuedTo), Csv(transaction.Remarks), transaction.BalanceAfter));
        return builder.ToString();
    }

    private string BuildSummaryCsv(IReadOnlyList<InventoryItemModel> items)
    {
        var builder = new StringBuilder();
        builder.AppendLine("Inventory Summary");
        builder.AppendLine("Metric,Value");
        builder.AppendLine($"Total Items,{items.Count}");
        builder.AppendLine($"Low Stock Items,{items.Count(item => item.Status == "Low Stock")}");
        builder.AppendLine($"Out of Stock Items,{items.Count(item => item.Status == "Out of Stock")}");
        builder.AppendLine($"Transactions,{_inventoryService.GetTransactions().Count}");
        return builder.ToString();
    }

    private static string Csv(string value) => $"\"{value.Replace("\"", "\"\"")}\"";
}
