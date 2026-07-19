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

        if (isAjax) return OperationResponse(result);

        TempData["ToastMessage"] = result.Message;
        return RedirectToPage();
    }

    public IActionResult OnPostUpdateItem()
    {
        if (!CanManageAccess()) return Forbid();
        RemoveUnrelatedModelStateErrors("SelectedItem");
        var isAjax = IsAjaxRequest();
        if (!ModelState.IsValid)
            return InvalidSubmission("editItem", isAjax);

        var result = _inventoryService.Update(SelectedItem, User.Identity?.Name);
        if (!result.Success)
        {
            ModelState.AddModelError(string.Empty, result.Message);
            return InvalidSubmission("editItem", isAjax);
        }

        if (isAjax) return OperationResponse(result);

        TempData["ToastMessage"] = result.Message;
        return RedirectToPage();
    }

    public IActionResult OnPostDeleteItem(string id)
    {
        if (!CanManageAccess()) return Forbid();
        var result = _inventoryService.Archive(id, User.Identity?.Name);
        if (IsAjaxRequest())
        {
            if (!result.Success)
                return new JsonResult(new { success = false, message = result.Message });

            return new JsonResult(new
            {
                success = true,
                message = result.Message,
                itemId = id,
                statistics = GetStatistics(),
                activity = GetRecentActivityDetails()
            });
        }

        TempData["ToastMessage"] = result.Message;
        return RedirectToPage();
    }

    public IActionResult OnPostStockIn()
    {
        if (!CanManageAccess()) return Forbid();
        RemoveUnrelatedModelStateErrors("StockIn");
        var isAjax = IsAjaxRequest();
        if (!ModelState.IsValid)
            return InvalidSubmission("stockIn", isAjax);

        var result = _inventoryService.StockIn(StockIn, User.Identity?.Name);
        if (!result.Success)
        {
            ModelState.AddModelError("StockIn.QuantityAdded", result.Message);
            return InvalidSubmission("stockIn", isAjax);
        }

        if (isAjax) return OperationResponse(result);

        TempData["ToastMessage"] = result.Message;
        return RedirectToPage();
    }

    public IActionResult OnPostStockOut()
    {
        if (!CanManageAccess()) return Forbid();
        RemoveUnrelatedModelStateErrors("StockOut");
        var isAjax = IsAjaxRequest();
        if (!ModelState.IsValid)
            return InvalidSubmission("stockOut", isAjax);

        var result = _inventoryService.StockOut(StockOut, User.Identity?.Name);
        if (!result.Success)
        {
            ModelState.AddModelError("StockOut.QuantityRemoved", result.Message);
            return InvalidSubmission("stockOut", isAjax);
        }

        if (isAjax) return OperationResponse(result);

        TempData["ToastMessage"] = result.Message;
        return RedirectToPage();
    }

    public IActionResult OnPostAdjustStock()
    {
        if (!CanManageAccess()) return Forbid();
        RemoveUnrelatedModelStateErrors("Adjustment");
        var isAjax = IsAjaxRequest();
        if (!ModelState.IsValid)
            return InvalidSubmission("adjustStock", isAjax);

        var result = _inventoryService.Adjust(Adjustment, User.Identity?.Name);
        if (!result.Success)
        {
            ModelState.AddModelError("Adjustment.AdjustmentQuantity", result.Message);
            return InvalidSubmission("adjustStock", isAjax);
        }

        if (isAjax) return OperationResponse(result);

        TempData["ToastMessage"] = result.Message;
        return RedirectToPage();
    }

    public IActionResult OnGetItemDetails(string id)
    {
        var item = _inventoryService.GetById(id);
        return item is null
            ? NotFound(new { success = false, message = "The selected inventory item was not found." })
            : new JsonResult(ToItemDetails(item));
    }

    public IActionResult OnGetExportReport(string type)
    {
        if (!CanViewReportAccess()) return Forbid();

        var items = GetInventorySnapshot();
        var normalizedType = type?.Trim().ToLowerInvariant();
        if (normalizedType is not ("current" or "low-stock" or "out-of-stock" or "movements" or "summary"))
            return BadRequest("The requested inventory report is not supported.");

        var csv = normalizedType switch
        {
            "low-stock" => BuildInventoryCsv("Low Stock Report", items.Where(item => InventoryStockStatus.IsLowStock(item.Quantity, item.MinimumStockLevel))),
            "out-of-stock" => BuildInventoryCsv("Out of Stock Report", items.Where(item => InventoryStockStatus.IsOutOfStock(item.Quantity, item.MinimumStockLevel))),
            "movements" => BuildTransactionCsv(),
            "summary" => BuildSummaryCsv(items),
            _ => BuildInventoryCsv("Current Inventory Report", items)
        };

        return File(Encoding.UTF8.GetBytes("\uFEFF" + csv), "text/csv", $"inventory-{normalizedType}.csv");
    }

    private void ResolvePageState()
    {
        EquipmentOptions = _inventoryService.GetEquipmentOptions().ToList();
        var allItems = GetInventorySnapshot();
        InventoryOptions = allItems;
        TotalInventoryItems = allItems.Count;
        LowStockCount = allItems.Count(item => InventoryStockStatus.IsLowStock(item.Quantity, item.MinimumStockLevel));
        OutOfStockCount = allItems.Count(item => InventoryStockStatus.IsOutOfStock(item.Quantity, item.MinimumStockLevel));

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
            filtered = filtered.Where(item =>
                item.ItemName.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                item.Id.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                item.Status.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                (item.Equipment?.Status?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (item.Equipment?.Condition?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        if (!string.IsNullOrWhiteSpace(StatusFilter) && !StatusFilter.Equals("All", StringComparison.OrdinalIgnoreCase))
            filtered = filtered.Where(item => InventoryStockStatus.Matches(item.Quantity, item.MinimumStockLevel, StatusFilter));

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
        var matchingItems = ApplyListingFilters(items).Count;
        return new
        {
            totalInventoryItems = items.Count,
            lowStockCount = items.Count(item => InventoryStockStatus.IsLowStock(item.Quantity, item.MinimumStockLevel)),
            outOfStockCount = items.Count(item => InventoryStockStatus.IsOutOfStock(item.Quantity, item.MinimumStockLevel)),
            trackedQuantity = items.Sum(item => item.Quantity),
            totalMatchingItems = matchingItems
        };
    }

    private IActionResult InvalidSubmission(string modal, bool isAjax)
    {
        if (isAjax) return new JsonResult(new { success = false, errors = GetValidationErrors(), message = "Please correct the highlighted fields." });
        ViewData["OpenModal"] = modal;
        ResolvePageState();
        return Page();
    }

    private JsonResult OperationResponse(InventoryOperationResult result) => new(new
    {
        success = true,
        message = result.Message,
        item = ToItemDetails(result.Item),
        statistics = GetStatistics(),
        activity = GetRecentActivityDetails()
    });

    private object[] GetRecentActivityDetails() => _inventoryService.GetTransactions()
        .Take(8)
        .Select(transaction => new
        {
            itemName = transaction.ItemName,
            type = transaction.Type,
            quantity = transaction.Quantity,
            transactionDate = transaction.TransactionDate.ToString("MMM dd, yyyy HH:mm"),
            userName = transaction.UserName,
            remarks = transaction.Remarks,
            balanceAfter = transaction.BalanceAfter
        })
        .Cast<object>()
        .ToArray();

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
            condition = item.Equipment?.Condition ?? "Good Condition",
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
        var selectedItems = items.ToList();
        var builder = new StringBuilder();
        builder.AppendLine(title);
        builder.AppendLine("Inventory ID,Equipment Name,Quantity,Stock Level,Stock Status,Equipment Status,Total Quantity,Available,Under Repair,Damaged");
        if (selectedItems.Count == 0)
        {
            builder.AppendLine("No matching inventory records.");
            return builder.ToString();
        }

        foreach (var item in selectedItems)
            builder.AppendLine(string.Join(",", Csv(item.Id), Csv(item.ItemName), item.Quantity, item.MinimumStockLevel, Csv(item.Status), Csv(item.Equipment?.Status ?? "Unknown"), item.Equipment?.TotalQuantity ?? item.Quantity, item.Equipment?.AvailableQuantity ?? item.Quantity, item.Equipment?.UnderRepairQuantity ?? 0, item.Equipment?.DamagedQuantity ?? 0));
        return builder.ToString();
    }

    private string BuildTransactionCsv()
    {
        var transactions = _inventoryService.GetTransactions();
        var currentItems = GetInventorySnapshot().ToDictionary(item => item.Id, StringComparer.OrdinalIgnoreCase);
        var builder = new StringBuilder();
        builder.AppendLine("Inventory Stock Movement Report");
        builder.AppendLine("Date,Inventory ID,Equipment Name,Type,Quantity,Stock Level,Stock Status,User,Reference Number,Purpose,Issued To,Remarks,Balance After");
        if (transactions.Count == 0)
        {
            builder.AppendLine("No inventory movement records.");
            return builder.ToString();
        }

        foreach (var transaction in transactions)
        {
            var currentItem = currentItems.GetValueOrDefault(transaction.InventoryItemId);
            builder.AppendLine(string.Join(",", Csv(transaction.TransactionDate.ToString("yyyy-MM-dd HH:mm")), Csv(transaction.InventoryItemId), Csv(transaction.ItemName), Csv(transaction.Type), transaction.Quantity,
                currentItem?.MinimumStockLevel.ToString() ?? string.Empty, Csv(currentItem?.Status ?? "Archived"), Csv(transaction.UserName), Csv(transaction.ReferenceNumber), Csv(transaction.Purpose), Csv(transaction.IssuedTo), Csv(transaction.Remarks), transaction.BalanceAfter));
        }
        return builder.ToString();
    }

    private string BuildSummaryCsv(IReadOnlyList<InventoryItemModel> items)
    {
        var builder = new StringBuilder();
        builder.AppendLine("Inventory Summary");
        builder.AppendLine("Metric,Value");
        builder.AppendLine($"Total Items,{items.Count}");
        builder.AppendLine($"Low Stock Items,{items.Count(item => InventoryStockStatus.IsLowStock(item.Quantity, item.MinimumStockLevel))}");
        builder.AppendLine($"Out of Stock Items,{items.Count(item => InventoryStockStatus.IsOutOfStock(item.Quantity, item.MinimumStockLevel))}");
        builder.AppendLine("Stock Level,Configured per inventory item");
        builder.AppendLine($"Transactions,{_inventoryService.GetTransactions().Count}");
        return builder.ToString();
    }

    private static string Csv(string value) => $"\"{value.Replace("\"", "\"\"")}\"";
}
