using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using System.Security.Claims;
using RMJHR_Gym_Management_System.Models;
using RMJHR_Gym_Management_System.Services;
using InventoryItemModel = RMJHR_Gym_Management_System.Models.InventoryItem;

namespace RMJHR_Gym_Management_System.Pages;

// Handles inventory management, stock operations, and inventory adjustments
public class InventoryManagementModel : PageModel
{
    private readonly IInventoryService _inventoryService;
    private readonly IStockInService _stockInService;
    private readonly IAdministratorPinService _administratorPinService;
    private readonly IStockReportService _stockReportService;
    private readonly IAppDateTimeProvider _clock;

    // Injects required inventory services
    public InventoryManagementModel(
        IInventoryService inventoryService,
        IStockInService stockInService,
        IAdministratorPinService administratorPinService,
        IStockReportService stockReportService,
        IAppDateTimeProvider clock)
    {
        _inventoryService = inventoryService;
        _stockInService = stockInService;
        _administratorPinService = administratorPinService;
        _stockReportService = stockReportService;
        _clock = clock;
    }

    // Inventory filters and pagination controls
    [BindProperty(SupportsGet = true)]
    public string SearchTerm { get; set; } = string.Empty;

    [BindProperty(SupportsGet = true)]
    public string SortField { get; set; } = "name";

    [BindProperty(SupportsGet = true)]
    public string SortDirection { get; set; } = "asc";

    [BindProperty(SupportsGet = true)]
    public int PageIndex { get; set; } = 1;

    [BindProperty(SupportsGet = true)]
    public string OpenModal { get; set; } = string.Empty;

    public int PageSize { get; } = 6;

    // Stores form data for inventory operations
    [BindProperty]
    public InventoryEditForm SelectedItem { get; set; } = new();

    [BindProperty]
    public InventoryStockInForm StockIn { get; set; } = new();

    [BindProperty]
    public InventoryAdjustmentForm Adjustment { get; set; } = new();

    [BindProperty]
    public AdministratorPinForm AdministratorPin { get; set; } = new();

    // Data displayed on inventory management page
    public List<InventoryItemModel> InventoryList { get; private set; } = new();
    public List<InventoryItemModel> InventoryOptions { get; private set; } = new();
    public List<InventoryTransaction> RecentActivity { get; private set; } = new();
    public IReadOnlyList<AdjustmentStockNumberOption> AdjustmentStockNumbers { get; private set; } = Array.Empty<AdjustmentStockNumberOption>();

    public int TotalInventoryItems { get; private set; }
    public int TrackedQuantity { get; private set; }
    public int TotalMatchingItems { get; private set; }
    public int TotalPages { get; private set; } = 1;
    public DateTime LocalToday => _clock.Today;

    // Checks user permissions for inventory actions
    public bool CanManageInventory => CanManageAccess();
    public bool CanStockInInventory => CanStockInAccess();
    public bool CanInitiateAdjustment => AppPermissions.CanManageInventory(User);
    public bool AdjustmentRequiresAdministratorPin => AppPermissions.CanManageInventory(User) && !AppPermissions.IsAdmin(User);
    public bool CanManageAdministratorPin => AppPermissions.IsAdmin(User);

    // Loads initial inventory page data
    public void OnGet() => ResolvePageState();

    // Updates inventory quantity and details
    public IActionResult OnPostUpdateItem()
    {
        if (!CanManageAccess()) return Forbid();
        RemoveUnrelatedModelStateErrors("SelectedItem");
        var isAjax = IsAjaxRequest();
        if (!ModelState.IsValid)
            return InvalidSubmission("editItem", isAjax);

        var result = _inventoryService.Update(SelectedItem, OperatorRole(), OperatorUserId());
        if (!result.Success)
        {
            ModelState.AddModelError(string.Empty, result.Message);
            return InvalidSubmission("editItem", isAjax);
        }

        if (isAjax) return OperationResponse(result);

        TempData["ToastMessage"] = result.Message;
        return RedirectToPage();
    }

    // Removes inventory item
    public IActionResult OnPostDeleteItem(string id)
    {
        if (!CanManageAccess()) return Forbid();
        var result = _inventoryService.Delete(id);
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

    // Creates stock-in transaction
    public async Task<IActionResult> OnPostStockIn()
    {
        if (!CanStockInAccess()) return Forbid();
        RemoveUnrelatedModelStateErrors("StockIn");
        var isAjax = IsAjaxRequest();
        ValidateStockInDelivery();
        if (!ModelState.IsValid)
            return InvalidSubmission("stockIn", isAjax);

        var result = await _stockInService.CreateDeliveryAsync(StockIn, OperatorRole(), OperatorUserId());
        if (!result.Success)
        {
            ModelState.AddModelError(string.Empty, result.Message);
            return InvalidSubmission("stockIn", isAjax);
        }

        if (isAjax) return StockInOperationResponse(result);

        TempData["ToastMessage"] = result.Message;
        return RedirectToPage();
    }

    // Updates inventory through stock adjustment
    public async Task<IActionResult> OnPostAdjustStock()
    {
        if (!CanInitiateAdjustment) return Forbid();
        RemoveUnrelatedModelStateErrors("Adjustment");
        var isAjax = IsAjaxRequest();
        ValidateAdjustmentTransaction();
        if (!ModelState.IsValid)
            return InvalidSubmission("adjustStock", isAjax);

        var authorizationResult = _inventoryService.AuthorizeAdjustment(new AdjustmentAuthorizationContext(
            AppPermissions.IsAdmin(User),
            AdjustmentRequiresAdministratorPin,
            OperatorRole(),
            OperatorUserId(),
            Adjustment.AdministratorPin));
        if (!authorizationResult.Success)
        {
            ModelState.AddModelError("Adjustment.AdministratorPin", authorizationResult.Message);
            return InvalidSubmission("adjustStock", isAjax);
        }

        var result = await _stockReportService.UpdateDeliveryAsync(new StockReportEditRequest
        {
            DeliveryReference = Adjustment.StockNumber,
            TransactionType = Adjustment.TransactionType,
            DeliveryDate = Adjustment.DeliveryDate,
            Supplier = Adjustment.Supplier,
            Items = Adjustment.Items.Select(item => new StockReportEditItemRequest
            {
                InventoryItemId = item.InventoryItemId,
                Quantity = item.Quantity
            }).ToList()
        }, OperatorRole(), OperatorUserId(), authorizationResult.AuthorisedBy);
        if (!result.Success)
        {
            ModelState.AddModelError(string.Empty, result.Message);
            return InvalidSubmission("adjustStock", isAjax);
        }

        if (isAjax) return AdjustmentOperationResponse(result);

        TempData["ToastMessage"] = result.Message;
        return RedirectToPage();
    }

    // Sets administrator PIN for secured adjustments
    public IActionResult OnPostSetAdministratorPin()
    {
        if (!CanManageAdministratorPin) return Forbid();
        RemoveUnrelatedModelStateErrors("AdministratorPin");
        var isAjax = IsAjaxRequest();
        if (!ModelState.IsValid)
            return InvalidSubmission("administratorPin", isAjax);

        var result = _administratorPinService.SetAdministratorPin(User.Identity?.Name ?? string.Empty, AdministratorPin.NewPin);
        if (!result.Success)
        {
            ModelState.AddModelError("AdministratorPin.NewPin", result.Message);
            return InvalidSubmission("administratorPin", isAjax);
        }

        if (isAjax) return new JsonResult(new { success = true, message = result.Message });

        TempData["ToastMessage"] = result.Message;
        return RedirectToPage();
    }

    // Retrieves inventory item details
    public IActionResult OnGetItemDetails(string id)
    {
        var item = _inventoryService.GetById(id);
        return item is null
            ? NotFound(new { success = false, message = "The selected inventory item was not found." })
            : new JsonResult(ToItemDetails(item));
    }

    public async Task<IActionResult> OnGetNextStockNumber()
    {
        if (!CanStockInAccess()) return Forbid();

        try
        {
            var stockNumber = await _stockInService.PreviewNextStockNumberAsync();
            return new JsonResult(new { success = true, stockNumber });
        }
        catch
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                success = false,
                message = "Stock number could not be generated. Please close and reopen Stock In."
            });
        }
    }

    public async Task<IActionResult> OnGetDeliveryDetails(string deliveryReference, string transactionType)
    {
        if (!CanInitiateAdjustment) return Forbid();

        var details = await _stockReportService.GetDeliveryDetailsAsync(deliveryReference, transactionType);
        return details is null
            ? NotFound(new { success = false, message = "The selected stock transaction could not be found." })
            : new JsonResult(new { success = true, delivery = details });
    }

    public async Task<IActionResult> OnGetStockInReceipt(string stockNumber)
    {
        if (!CanStockInAccess()) return Forbid();

        var details = await _stockReportService.GetDeliveryDetailsAsync(stockNumber, "Stock In");
        if (details is null) return NotFound("The selected stock-in transaction could not be found.");

        return new PartialViewResult
        {
            ViewName = "_StockInSummaryReceipt",
            ViewData = new ViewDataDictionary<StockReportDeliveryDetails>(ViewData, details)
        };
    }

    // Loads inventory data, filtering, sorting, and pagination
    private void ResolvePageState()
    {
        if (StockIn.DeliveryDate == default) StockIn.DeliveryDate = LocalToday;
        if (Adjustment.DeliveryDate == default) Adjustment.DeliveryDate = LocalToday;

        var allItems = GetInventorySnapshot();
        InventoryOptions = allItems;
        AdjustmentStockNumbers = _inventoryService.GetAdjustmentStockNumbers();
        TotalInventoryItems = allItems.Count;
        TrackedQuantity = allItems.Sum(item => item.Quantity);

        var filtered = ApplyListingFilters(allItems);
        TotalMatchingItems = filtered.Count;
        TotalPages = Math.Max(1, (int)Math.Ceiling(TotalMatchingItems / (double)PageSize));
        PageIndex = Math.Clamp(PageIndex <= 0 ? 1 : PageIndex, 1, TotalPages);
        InventoryList = filtered.Skip((PageIndex - 1) * PageSize).Take(PageSize).ToList();
        RecentActivity = _inventoryService.GetTransactions().Take(8).ToList();
    }

    
    private List<InventoryItemModel> GetInventorySnapshot() => _inventoryService.GetActiveItems().ToList();

    // Applies search and sorting filters
    private List<InventoryItemModel> ApplyListingFilters(IEnumerable<InventoryItemModel> source)
    {
        var filtered = source;
        if (!string.IsNullOrWhiteSpace(SearchTerm))
        {
            var search = SearchTerm.Trim();
            var transactions = _inventoryService.GetTransactions();
            var historyMatches = transactions
                .Where(transaction => transaction.ReferenceNumber.Contains(search, StringComparison.OrdinalIgnoreCase))
                .Select(transaction => transaction.InventoryItemId)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            filtered = filtered.Where(item =>
                item.ItemName.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                item.EquipmentId.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                ((item.Equipment?.Description ?? string.Empty).Contains(search, StringComparison.OrdinalIgnoreCase)) ||
                item.Id.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                historyMatches.Contains(item.Id));
        }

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
        activity = GetRecentActivityDetails(),
        adjustmentStockNumbers = _inventoryService.GetAdjustmentStockNumbers()
    });

    private JsonResult StockInOperationResponse(StockInOperationResult result) => new(new
    {
        success = true,
        message = result.Message,
        stockNumber = result.StockNumber,
        items = (result.Items ?? Array.Empty<InventoryItemModel>()).Select(item => ToItemDetails(item, result.StockNumber)).ToArray(),
        statistics = GetStatistics(),
        activity = GetRecentActivityDetails()
    });

    private JsonResult AdjustmentOperationResponse(StockReportMutationResult result) => new(new
    {
        success = true,
        message = result.Message,
        items = GetInventorySnapshot().Select(item => ToItemDetails(item)).ToArray(),
        statistics = GetStatistics(),
        activity = GetRecentActivityDetails(),
        adjustmentStockNumbers = _inventoryService.GetAdjustmentStockNumbers()
    });

    private object[] GetRecentActivityDetails() => _inventoryService.GetTransactions()
        .Take(8)
        .Select(transaction => new
        {
            itemName = transaction.ItemName,
            description = transaction.InventoryItem?.Equipment?.Description ?? string.Empty,
            type = transaction.Type,
            quantity = transaction.Quantity,
            transactionDate = transaction.TransactionDate.ToString("MMM dd, yyyy HH:mm"),
            userName = StaffDisplayName.ForStockReportRole(transaction.CreatedByUser, transaction.UserName),
            referenceNumber = transaction.ReferenceNumber,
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

    private static object ToItemDetails(InventoryItemModel? item, string referenceNumber = "")
    {
        if (item is null) return new { };
        return new
        {
            id = item.Id,
            equipmentId = item.EquipmentId,
            itemName = item.ItemName,
            description = item.Equipment?.Description ?? string.Empty,
            quantity = item.Quantity,
            stockLevel = item.MinimumStockLevel,
            availableQuantity = item.Equipment?.AvailableQuantity ?? item.Quantity,
            referenceNumber
        };
    }

    // Validates stock-in transaction data
    private void ValidateStockInDelivery()
    {
        StockIn.Items = StockIn.Items
            .Where(item => !string.IsNullOrWhiteSpace(item.ItemId) || item.QuantityAdded > 0)
            .ToList();

        if (StockIn.Items.Count == 0)
            ModelState.AddModelError("StockIn.Items", "Add at least one equipment item before saving.");

        if (StockIn.DeliveryDate.Date > LocalToday)
            ModelState.AddModelError("StockIn.DeliveryDate", "Delivery Date cannot be in the future.");

        var duplicateItem = StockIn.Items
            .Select(item => item.ItemId?.Trim() ?? string.Empty)
            .Where(itemId => !string.IsNullOrWhiteSpace(itemId))
            .GroupBy(itemId => itemId, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(group => group.Count() > 1);
        if (duplicateItem is not null)
            ModelState.AddModelError("StockIn.Items", "This inventory item has already been added to the current Stock In transaction.");
    }

    // Validates inventory adjustment data
    private void ValidateAdjustmentTransaction()
    {
        Adjustment.Items = Adjustment.Items
            .Where(item => !string.IsNullOrWhiteSpace(item.InventoryItemId) || item.Quantity > 0)
            .ToList();

        var matchingTransaction = _inventoryService.GetAdjustmentStockNumbers()
            .SingleOrDefault(item =>
                item.StockNumber.Equals(Adjustment.StockNumber?.Trim() ?? string.Empty, StringComparison.OrdinalIgnoreCase) &&
                item.TransactionType.Equals(Adjustment.TransactionType?.Trim() ?? string.Empty, StringComparison.OrdinalIgnoreCase));

        if (!string.IsNullOrWhiteSpace(Adjustment.StockNumber) && matchingTransaction is null)
            ModelState.AddModelError("Adjustment.StockNumber", "Select a valid stock number.");

        if (Adjustment.DeliveryDate == default)
            ModelState.AddModelError("Adjustment.DeliveryDate", "Delivery date is required.");

        if (Adjustment.DeliveryDate.Date > LocalToday)
            ModelState.AddModelError("Adjustment.DeliveryDate", "Delivery Date cannot be in the future.");

        if (Adjustment.Items.Count == 0)
            ModelState.AddModelError("Adjustment.Items", "At least one inventory item is required.");

        if (Adjustment.Items.Any(item => string.IsNullOrWhiteSpace(item.InventoryItemId)))
            ModelState.AddModelError("Adjustment.Items", "Select an inventory item for every row.");

        if (Adjustment.Items.Any(item => item.Quantity < 1))
            ModelState.AddModelError("Adjustment.Items", "Quantity must be greater than 0.");

        var duplicateItem = Adjustment.Items
            .Select(item => item.InventoryItemId?.Trim() ?? string.Empty)
            .Where(itemId => !string.IsNullOrWhiteSpace(itemId))
            .GroupBy(itemId => itemId, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(group => group.Count() > 1);
        if (duplicateItem is not null)
            ModelState.AddModelError("Adjustment.Items", "Duplicate equipment rows are not allowed in the same transaction.");
    }

    private bool CanManageAccess() => AppPermissions.CanManageInventory(User);

    private bool CanStockInAccess() => AppPermissions.CanManageInventory(User);

    private string OperatorRole() => AppRoles.Label(User.FindFirstValue(ClaimTypes.Role));

    private int? OperatorUserId() =>
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId) ? userId : null;
}
