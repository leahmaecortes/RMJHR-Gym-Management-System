using RJHMR_Gym_Management_System.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using InventoryManagementItem = RJHMR_Gym_Management_System.Models.InventoryItem;
using System.Globalization;
using System.Text;

namespace RJHMR_Gym_Management_System.Pages
{
    public class InventoryManagementModel : PageModel
    {
        private static readonly object StoreLock = new();

        private static readonly List<InventoryManagementItem> _items = new();

        private static readonly List<InventoryTransaction> _transactions = new();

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

        public List<InventoryManagementItem> InventoryList { get; set; } = new();
        public List<InventoryManagementItem> InventoryOptions { get; set; } = new();
        public List<InventoryTransaction> RecentActivity { get; set; } = new();
        public List<Equipment> EquipmentOptions { get; set; } = new();

        public int TotalInventoryItems { get; private set; }
        public int LowStockCount { get; private set; }
        public int OutOfStockCount { get; private set; }
        public int TotalMatchingItems { get; private set; }
        public int TotalPages { get; private set; } = 1;

        public bool CanManageInventory => CanManageAccess();
        public bool CanViewReports => CanViewReportAccess();

        public void OnGet() => ResolvePageState();

        public JsonResult OnGetEquipmentOptions()
        {
            return new JsonResult(EquipmentCatalog.GetSnapshot()
                .Select(equipment => new
                {
                    id = equipment.Id,
                    name = equipment.Name
                })
                .ToList());
        }

        public static bool IsEquipmentReferenced(string equipmentId)
        {
            lock (StoreLock)
            {
                return _items.Any(item => !item.IsDeleted && item.EquipmentId == equipmentId);
            }
        }

        public IActionResult OnPostAddItem()
        {
            if (!CanManageAccess()) return Forbid();

            RemoveUnrelatedModelStateErrors("NewItem");
            var isAjaxRequest = Request.Headers["X-Requested-With"] == "XMLHttpRequest";

            if (!ModelState.IsValid)
            {
                if (isAjaxRequest)
                {
                    return new JsonResult(new
                    {
                        success = false,
                        errors = GetValidationErrors()
                    });
                }

                ViewData["OpenModal"] = "addItem";
                ResolvePageState();
                return Page();
            }

            InventoryManagementItem? createdItem = null;
            lock (StoreLock)
            {
                var equipment = EquipmentCatalog.Find(NewItem.EquipmentId.Trim());
                if (equipment == null)
                {
                    ModelState.AddModelError("NewItem.EquipmentId", "Select an existing equipment item.");
                    if (isAjaxRequest)
                    {
                        return new JsonResult(new
                        {
                            success = false,
                            errors = GetValidationErrors()
                        });
                    }

                    ViewData["OpenModal"] = "addItem";
                    ResolvePageState();
                    return Page();
                }

                if (_items.Any(item => !item.IsDeleted && item.EquipmentId == NewItem.EquipmentId.Trim()))
                {
                    ModelState.AddModelError("NewItem.EquipmentId", "This equipment already has an inventory record.");
                    if (isAjaxRequest)
                    {
                        return new JsonResult(new
                        {
                            success = false,
                            errors = GetValidationErrors()
                        });
                    }

                    ViewData["OpenModal"] = "addItem";
                    ResolvePageState();
                    return Page();
                }

                createdItem = new InventoryManagementItem
                {
                    Id = GenerateItemId(),
                    EquipmentId = NewItem.EquipmentId.Trim(),
                    Quantity = NewItem.Quantity,
                    MinimumStockLevel = NewItem.MinimumStockLevel,
                    StorageLocation = NewItem.StorageLocation?.Trim() ?? string.Empty,
                    Notes = NewItem.Notes?.Trim() ?? string.Empty,
                    CreatedAt = DateTime.Now,
                    UpdatedAt = DateTime.Now
                };

                createdItem.Equipment = equipment;
                _items.Add(createdItem);
                RecordTransaction(createdItem, "Adjustment", createdItem.Quantity, $"Initial stock entry for {equipment.Name}", createdItem.Quantity);
            }

            if (isAjaxRequest)
            {
                var allItems = GetInventorySnapshot();
                return new JsonResult(new
                {
                    success = true,
                    item = ToItemDetails(createdItem),
                    statistics = new
                    {
                        totalInventoryItems = allItems.Count,
                        lowStockCount = allItems.Count(item => item.Status == "Low Stock"),
                        outOfStockCount = allItems.Count(item => item.Status == "Out of Stock"),
                        trackedQuantity = allItems.Sum(item => item.Quantity)
                    }
                });
            }

            TempData["ToastMessage"] = "Inventory item added";
            return RedirectToPage();
        }

        public IActionResult OnPostUpdateItem()
        {
            if (!CanManageAccess()) return Forbid();

            if (!ModelState.IsValid)
            {
                ViewData["OpenModal"] = "editItem";
                ResolvePageState();
                return Page();
            }

            lock (StoreLock)
            {
                var item = _items.FirstOrDefault(entry => entry.Id == SelectedItem.Id);
                if (item == null)
                {
                    ModelState.AddModelError(string.Empty, "The selected inventory item was not found.");
                    ViewData["OpenModal"] = "editItem";
                    ResolvePageState();
                    return Page();
                }

                var previousQuantity = item.Quantity;
                item.Quantity = SelectedItem.Quantity;
                item.MinimumStockLevel = SelectedItem.MinimumStockLevel;
                item.StorageLocation = SelectedItem.StorageLocation.Trim();
                item.Notes = SelectedItem.Notes.Trim();
                item.UpdatedAt = DateTime.Now;

                if (previousQuantity != item.Quantity)
                {
                    RecordTransaction(item, "Adjustment", Math.Abs(item.Quantity - previousQuantity), "Manual inventory adjustment", item.Quantity);
                }
            }

            TempData["ToastMessage"] = "Inventory item updated";
            return RedirectToPage();
        }

        public IActionResult OnPostDeleteItem(string id)
        {
            if (!CanManageAccess()) return Forbid();

            lock (StoreLock)
            {
                var item = _items.FirstOrDefault(entry => entry.Id == id);
                if (item != null)
                {
                    _items.Remove(item);
                    TempData["ToastMessage"] = "Inventory item deleted";
                }
            }

            return RedirectToPage();
        }

        public IActionResult OnPostStockIn()
        {
            if (!CanManageAccess()) return Forbid();
            if (!ModelState.IsValid)
            {
                ViewData["OpenModal"] = "stockIn";
                ResolvePageState();
                return Page();
            }

            lock (StoreLock)
            {
                var item = _items.FirstOrDefault(entry => entry.Id == StockIn.ItemId);
                if (item == null)
                {
                    ModelState.AddModelError("StockIn.ItemId", "Select a valid inventory item.");
                    ViewData["OpenModal"] = "stockIn";
                    ResolvePageState();
                    return Page();
                }

                item.Quantity += StockIn.QuantityAdded;
                item.UpdatedAt = DateTime.Now;
                RecordTransaction(item, "Stock In", StockIn.QuantityAdded, StockIn.Remarks, item.Quantity, StockIn.ReferenceNumber, transactionDate: StockIn.Date);
            }

            TempData["ToastMessage"] = "Stock in recorded";
            return RedirectToPage();
        }

        public IActionResult OnPostStockOut()
        {
            if (!CanManageAccess()) return Forbid();
            if (!ModelState.IsValid)
            {
                ViewData["OpenModal"] = "stockOut";
                ResolvePageState();
                return Page();
            }

            lock (StoreLock)
            {
                var item = _items.FirstOrDefault(entry => entry.Id == StockOut.ItemId);
                if (item == null)
                {
                    ModelState.AddModelError("StockOut.ItemId", "Select a valid inventory item.");
                    ViewData["OpenModal"] = "stockOut";
                    ResolvePageState();
                    return Page();
                }

                if (StockOut.QuantityRemoved > item.Quantity)
                {
                    ModelState.AddModelError("StockOut.QuantityRemoved", "Cannot remove more than the available quantity.");
                    ViewData["OpenModal"] = "stockOut";
                    ResolvePageState();
                    return Page();
                }

                item.Quantity -= StockOut.QuantityRemoved;
                item.UpdatedAt = DateTime.Now;
                RecordTransaction(item, "Stock Out", StockOut.QuantityRemoved, StockOut.Remarks, item.Quantity, purpose: StockOut.Purpose, issuedTo: StockOut.IssuedTo, transactionDate: StockOut.Date);
            }

            TempData["ToastMessage"] = "Stock out recorded";
            return RedirectToPage();
        }

        public IActionResult OnPostAdjustStock()
        {
            if (!CanManageAccess()) return Forbid();
            if (!ModelState.IsValid)
            {
                ViewData["OpenModal"] = "adjustStock";
                ResolvePageState();
                return Page();
            }

            lock (StoreLock)
            {
                var item = _items.FirstOrDefault(entry => entry.Id == Adjustment.ItemId);
                if (item == null)
                {
                    ModelState.AddModelError("Adjustment.ItemId", "Select a valid inventory item.");
                    ViewData["OpenModal"] = "adjustStock";
                    ResolvePageState();
                    return Page();
                }

                var previousQuantity = item.Quantity;
                item.Quantity = Adjustment.NewQuantity;
                item.UpdatedAt = DateTime.Now;
                RecordTransaction(item, "Adjustment", Math.Abs(previousQuantity - item.Quantity), Adjustment.Remarks, item.Quantity, transactionDate: Adjustment.Date);
            }

            TempData["ToastMessage"] = "Inventory adjusted";
            return RedirectToPage();
        }

        public JsonResult OnGetItemDetails(string id)
        {
            var item = GetInventorySnapshot().FirstOrDefault(entry => entry.Id == id);
            return new JsonResult(ToItemDetails(item));
        }

        public IActionResult OnGetExportReport(string type)
        {
            if (!CanViewReportAccess()) return Forbid();

            var fileName = $"inventory-{type}.csv";
            var csv = type switch
            {
                "low-stock" => BuildInventoryCsv("Low Stock Report", GetInventorySnapshot().Where(item => item.Status == "Low Stock")),
                "out-of-stock" => BuildInventoryCsv("Out of Stock Report", GetInventorySnapshot().Where(item => item.Status == "Out of Stock")),
                "movements" => BuildTransactionCsv(),
                "summary" => BuildSummaryCsv(),
                _ => BuildInventoryCsv("Current Inventory Report", GetInventorySnapshot())
            };

            return File(Encoding.UTF8.GetBytes("\uFEFF" + csv), "text/csv", fileName);
        }

        private void ResolvePageState()
        {
            EquipmentOptions = EquipmentCatalog.GetSnapshot();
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
            RecentActivity = GetTransactionSnapshot().OrderByDescending(entry => entry.TransactionDate).Take(8).ToList();
        }

        private List<InventoryManagementItem> ApplyListingFilters(List<InventoryManagementItem> items)
        {
            var filtered = items.AsEnumerable();
            if (!string.IsNullOrWhiteSpace(SearchTerm))
            {
                filtered = filtered.Where(item =>
                    item.ItemName.Contains(SearchTerm, StringComparison.OrdinalIgnoreCase) ||
                    item.Id.Contains(SearchTerm, StringComparison.OrdinalIgnoreCase));
            }

            if (!string.IsNullOrWhiteSpace(StatusFilter) && StatusFilter != "All")
            {
                filtered = filtered.Where(item => item.Status.Equals(StatusFilter, StringComparison.OrdinalIgnoreCase));
            }

            filtered = SortField switch
            {
                "quantity" => SortDirection == "asc" ? filtered.OrderBy(item => item.Quantity) : filtered.OrderByDescending(item => item.Quantity),
                "minimum" => SortDirection == "asc" ? filtered.OrderBy(item => item.MinimumStockLevel) : filtered.OrderByDescending(item => item.MinimumStockLevel),
                _ => SortDirection == "desc" ? filtered.OrderByDescending(item => item.ItemName) : filtered.OrderBy(item => item.ItemName)
            };

            return filtered.ToList();
        }

        private static List<InventoryManagementItem> GetInventorySnapshot()
        {
            lock (StoreLock)
            {
                return _items.Where(item => !item.IsDeleted).Select(CloneItem).Select(AttachEquipment).ToList();
            }
        }

        private static List<InventoryTransaction> GetTransactionSnapshot()
        {
            lock (StoreLock)
            {
                return _transactions.Select(transaction => new InventoryTransaction
                {
                    Id = transaction.Id,
                    InventoryItemId = transaction.InventoryItemId,
                    ItemName = transaction.ItemName,
                    Type = transaction.Type,
                    Quantity = transaction.Quantity,
                    TransactionDate = transaction.TransactionDate,
                    UserName = transaction.UserName,
                    ReferenceNumber = transaction.ReferenceNumber,
                    Purpose = transaction.Purpose,
                    IssuedTo = transaction.IssuedTo,
                    Remarks = transaction.Remarks,
                    BalanceAfter = transaction.BalanceAfter
                }).ToList();
            }
        }

        private static InventoryManagementItem CloneItem(InventoryManagementItem item) => new()
        {
            Id = item.Id,
            EquipmentId = item.EquipmentId,
            Quantity = item.Quantity,
            MinimumStockLevel = item.MinimumStockLevel,
            StorageLocation = item.StorageLocation,
            Notes = item.Notes,
            IsDeleted = item.IsDeleted,
            CreatedAt = item.CreatedAt,
            UpdatedAt = item.UpdatedAt,
            DeletedAt = item.DeletedAt
        };

        private static InventoryManagementItem AttachEquipment(InventoryManagementItem item)
        {
            item.Equipment = EquipmentCatalog.Find(item.EquipmentId);
            return item;
        }

        private static object ToItemDetails(InventoryManagementItem? item)
        {
            if (item == null) return new { };
            return new
            {
                id = item.Id,
                equipmentId = item.EquipmentId,
                itemName = item.ItemName,
                quantity = item.Quantity,
                minimumStockLevel = item.MinimumStockLevel,
                storageLocation = item.StorageLocation,
                notes = item.Notes,
                status = item.Status
            };
        }

        private static string GenerateItemId()
        {
            var maxId = _items.Select(item => item.Id.Replace("INV-", string.Empty))
                .Where(value => int.TryParse(value, out _))
                .Select(int.Parse).DefaultIfEmpty(0).Max();
            return $"INV-{maxId + 1:D3}";
        }

        private static long GetNextTransactionId() => _transactions.Select(transaction => transaction.Id).DefaultIfEmpty(0).Max() + 1;

        private void RemoveUnrelatedModelStateErrors(string propertyPrefix)
        {
            var unrelatedKeys = ModelState.Keys
                .Where(key => !key.Equals(propertyPrefix, StringComparison.OrdinalIgnoreCase) &&
                              !key.StartsWith(propertyPrefix + ".", StringComparison.OrdinalIgnoreCase))
                .ToList();

            foreach (var key in unrelatedKeys)
            {
                ModelState.Remove(key);
            }
        }

        private Dictionary<string, string[]> GetValidationErrors()
        {
            return ModelState
                .Where(entry => entry.Value?.Errors.Count > 0)
                .ToDictionary(
                    entry => entry.Key,
                    entry => entry.Value!.Errors
                        .Select(error => string.IsNullOrWhiteSpace(error.ErrorMessage) ? "The value is invalid." : error.ErrorMessage)
                        .ToArray());
        }

        private void RecordTransaction(
            InventoryManagementItem item,
            string type,
            int quantity,
            string remarks,
            int balanceAfter,
            string referenceNumber = "",
            string purpose = "",
            string issuedTo = "",
            DateTime? transactionDate = null)
        {
            _transactions.Add(new InventoryTransaction
            {
                Id = GetNextTransactionId(),
                InventoryItemId = item.Id,
                ItemName = item.ItemName,
                Type = type,
                Quantity = quantity,
                TransactionDate = transactionDate ?? DateTime.Now,
                UserName = User?.Identity?.Name ?? "System",
                ReferenceNumber = referenceNumber,
                Purpose = purpose,
                IssuedTo = issuedTo,
                Remarks = remarks,
                BalanceAfter = balanceAfter
            });
        }

        private bool CanManageAccess() => User?.Identity?.IsAuthenticated != true || User.IsInRole("Admin") || User.IsInRole("Manager");

        private bool CanViewReportAccess() => User?.Identity?.IsAuthenticated != true || User.IsInRole("Admin") || User.IsInRole("Manager") || User.IsInRole("Supervisor") || User.IsInRole("Viewer");

        private string BuildInventoryCsv(string title, IEnumerable<InventoryManagementItem> items)
        {
            var builder = new StringBuilder();
            builder.AppendLine(title);
            builder.AppendLine("Inventory ID,Equipment Name,Quantity,Minimum Stock Level,Stock Status,Storage Location,Notes");
            foreach (var item in items)
            {
                builder.AppendLine(string.Join(",", Csv(item.Id), Csv(item.ItemName), item.Quantity, item.MinimumStockLevel, Csv(item.Status), Csv(item.StorageLocation), Csv(item.Notes)));
            }
            return builder.ToString();
        }

        private string BuildTransactionCsv()
        {
            var builder = new StringBuilder();
            builder.AppendLine("Inventory Stock Movement Report");
            builder.AppendLine("Date,Inventory ID,Equipment Name,Type,Quantity,User,Reference Number,Purpose,Issued To,Remarks,Balance After");
            foreach (var transaction in GetTransactionSnapshot().OrderByDescending(entry => entry.TransactionDate))
            {
                builder.AppendLine(string.Join(",", Csv(transaction.TransactionDate.ToString("yyyy-MM-dd HH:mm")), Csv(transaction.InventoryItemId), Csv(transaction.ItemName), Csv(transaction.Type), transaction.Quantity, Csv(transaction.UserName), Csv(transaction.ReferenceNumber), Csv(transaction.Purpose), Csv(transaction.IssuedTo), Csv(transaction.Remarks), transaction.BalanceAfter));
            }
            return builder.ToString();
        }

        private string BuildSummaryCsv()
        {
            var inventory = GetInventorySnapshot();
            var builder = new StringBuilder();
            builder.AppendLine("Inventory Summary");
            builder.AppendLine("Metric,Value");
            builder.AppendLine($"Total Items,{inventory.Count}");
            builder.AppendLine($"Low Stock Items,{inventory.Count(item => item.Status == "Low Stock")}");
            builder.AppendLine($"Out of Stock Items,{inventory.Count(item => item.Status == "Out of Stock")}");
            builder.AppendLine($"Transactions,{GetTransactionSnapshot().Count}");
            return builder.ToString();
        }

        private static string Csv(string value) => $"\"{value.Replace("\"", "\"\"")}\"";
    }
}
