using GymManagement.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System.Globalization;
using System.Linq;
using System.Text;

namespace RJHMR_Gym_Management_System.Pages
{
    public class InventoryManagementModel : PageModel
    {
        private static readonly object StoreLock = new();

        private static List<InventoryCategory> _categories = new()
        {
            new() { Id = 1, Name = "Cardio", Description = "Machines and conditioning equipment" },
            new() { Id = 2, Name = "Strength", Description = "Free weights and resistance equipment" },
            new() { Id = 3, Name = "Recovery", Description = "Mobility and recovery tools" },
            new() { Id = 4, Name = "Accessories", Description = "General support inventory" },
            new() { Id = 5, Name = "Maintenance", Description = "Cleaning and maintenance supplies" }
        };

        private static List<InventorySupplier> _suppliers = new()
        {
            new() { Id = 1, SupplierName = "Prime Fitness Supply", ContactPerson = "A. Santos", Phone = "09171234567", Email = "orders@primefitness.example", Address = "Makati City" },
            new() { Id = 2, SupplierName = "Elite Gym Distributors", ContactPerson = "M. Reyes", Phone = "09182345678", Email = "sales@elitegym.example", Address = "Quezon City" },
            new() { Id = 3, SupplierName = "Motion Pro Traders", ContactPerson = "K. Dela Cruz", Phone = "09193456789", Email = "hello@motionpro.example", Address = "Pasig City" }
        };

        private static List<InventoryItem> _items = new()
        {
            new() { Id = "INV-000001", EquipmentId = "EQP-000001", CategoryId = 1, Quantity = 6, Unit = "pcs", MinimumStockLevel = 2, Cost = 1850m, SupplierId = 1, StorageLocation = "Storage A-01", Notes = "Rotate stock monthly" },
            new() { Id = "INV-000002", EquipmentId = "EQP-000002", CategoryId = 2, Quantity = 18, Unit = "sets", MinimumStockLevel = 6, Cost = 650m, SupplierId = 2, StorageLocation = "Rack B-03", Notes = "Count weekly" },
            new() { Id = "INV-000003", EquipmentId = "EQP-000003", CategoryId = 2, Quantity = 2, Unit = "pcs", MinimumStockLevel = 5, Cost = 480m, SupplierId = 3, StorageLocation = "Shelf C-02", Notes = "Low turnover" },
            new() { Id = "INV-000004", EquipmentId = "EQP-000004", CategoryId = 2, Quantity = 0, Unit = "pcs", MinimumStockLevel = 1, Cost = 350m, SupplierId = 1, StorageLocation = "Shelf C-01", Notes = "Awaiting replenishment" },
            new() { Id = "INV-000005", EquipmentId = "EQP-000005", CategoryId = 3, Quantity = 14, Unit = "pcs", MinimumStockLevel = 4, Cost = 120m, SupplierId = 2, StorageLocation = "Studio Cabinet", Notes = "Keep sealed" },
            new() { Id = "INV-000006", EquipmentId = "EQP-000006", CategoryId = 4, Quantity = 3, Unit = "sets", MinimumStockLevel = 4, Cost = 520m, SupplierId = 3, StorageLocation = "Shelf C-04", Notes = string.Empty }
        };

        private static List<InventoryTransaction> _transactions = new()
        {
            new() { Id = 1, InventoryItemId = "INV-000005", ItemName = "Yoga Mat", Type = "Stock In", Quantity = 12, TransactionDate = DateTime.Now.AddDays(-3), UserName = "System", SupplierName = "Elite Gym Distributors", ReferenceNumber = "GRN-00142", Purpose = string.Empty, IssuedTo = string.Empty, Remarks = "Monthly restock", BalanceAfter = 14 },
            new() { Id = 2, InventoryItemId = "INV-000004", ItemName = "Cable Machine", Type = "Stock Out", Quantity = 4, TransactionDate = DateTime.Now.AddDays(-2), UserName = "System", SupplierName = string.Empty, ReferenceNumber = string.Empty, Purpose = "Floor class", IssuedTo = "Front Desk", Remarks = "Issued to class schedule", BalanceAfter = 0 },
            new() { Id = 3, InventoryItemId = "INV-000003", ItemName = "Bench Press", Type = "Adjustment", Quantity = 1, TransactionDate = DateTime.Now.AddDays(-1), UserName = "System", SupplierName = string.Empty, ReferenceNumber = string.Empty, Purpose = string.Empty, IssuedTo = string.Empty, Remarks = "Audit correction", BalanceAfter = 2 }
        };

        [BindProperty(SupportsGet = true)]
        public string SearchTerm { get; set; } = string.Empty;

        [BindProperty(SupportsGet = true)]
        public int? CategoryFilter { get; set; }

        [BindProperty(SupportsGet = true)]
        public string StatusFilter { get; set; } = "All";

        [BindProperty(SupportsGet = true)]
        public string SortField { get; set; } = "updated";

        [BindProperty(SupportsGet = true)]
        public string SortDirection { get; set; } = "desc";

        [BindProperty(SupportsGet = true)]
        public int PageIndex { get; set; } = 1;

        public int PageSize { get; } = 6;

        [BindProperty]
        public InventoryItemForm NewItem { get; set; } = new();

        [BindProperty]
        public InventoryItemForm SelectedItem { get; set; } = new();

        [BindProperty]
        public InventoryStockInForm StockIn { get; set; } = new();

        [BindProperty]
        public InventoryStockOutForm StockOut { get; set; } = new();

        [BindProperty]
        public InventoryAdjustmentForm Adjustment { get; set; } = new();

        [BindProperty]
        public InventoryCategoryForm NewCategory { get; set; } = new();

        [BindProperty]
        public InventoryCategoryForm SelectedCategory { get; set; } = new();

        [BindProperty]
        public InventorySupplierForm NewSupplier { get; set; } = new();

        [BindProperty]
        public InventorySupplierForm SelectedSupplier { get; set; } = new();

        public List<InventoryItem> InventoryList { get; set; } = new();
        public List<InventoryItem> InventoryOptions { get; set; } = new();
        public List<InventoryCategory> CategoryList { get; set; } = new();
        public List<InventorySupplier> SupplierList { get; set; } = new();
        public List<InventoryTransaction> RecentActivity { get; set; } = new();

        public int TotalInventoryItems { get; private set; }
        public int LowStockCount { get; private set; }
        public int OutOfStockCount { get; private set; }
        public decimal TotalInventoryValue { get; private set; }
        public int TotalMatchingItems { get; private set; }
        public int TotalPages { get; private set; } = 1;

        public bool CanManageInventory => CanManageAccess();
        public bool CanViewReports => CanViewReportAccess();

        public void OnGet()
        {
            ResolvePageState();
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
            if (!CanManageAccess())
            {
                return Forbid();
            }

            if (!ModelState.IsValid)
            {
                ViewData["OpenModal"] = "addItem";
                ResolvePageState();
                return Page();
            }

            if (!NewItem.CategoryId.HasValue)
            {
                ModelState.AddModelError("NewItem.CategoryId", "Category is required.");
            }

            if (!NewItem.SupplierId.HasValue)
            {
                ModelState.AddModelError("NewItem.SupplierId", "Supplier is required.");
            }

            if (!ModelState.IsValid)
            {
                ViewData["OpenModal"] = "addItem";
                ResolvePageState();
                return Page();
            }

            var newCategoryId = NewItem.CategoryId.GetValueOrDefault();
            var newSupplierId = NewItem.SupplierId.GetValueOrDefault();

            lock (StoreLock)
            {
                var equipment = EquipmentCatalog.Find(NewItem.EquipmentId);
                if (equipment == null)
                {
                    ModelState.AddModelError("NewItem.EquipmentId", "Select an existing equipment item.");
                    ViewData["OpenModal"] = "addItem";
                    ResolvePageState();
                    return Page();
                }

                if (_items.Any(item => !item.IsDeleted && item.EquipmentId == NewItem.EquipmentId))
                {
                    ModelState.AddModelError("NewItem.EquipmentId", "This equipment already has an inventory record.");
                    ViewData["OpenModal"] = "addItem";
                    ResolvePageState();
                    return Page();
                }

                var item = new InventoryItem
                {
                    Id = GenerateItemId(),
                    EquipmentId = NewItem.EquipmentId.Trim(),
                    CategoryId = newCategoryId,
                    Quantity = NewItem.Quantity,
                    Unit = NewItem.Unit.Trim(),
                    MinimumStockLevel = NewItem.MinimumStockLevel,
                    Cost = NewItem.Cost,
                    SupplierId = newSupplierId,
                    StorageLocation = NewItem.StorageLocation.Trim(),
                    Notes = NewItem.Notes.Trim(),
                    CreatedAt = DateTime.Now,
                    UpdatedAt = DateTime.Now
                };

                _items.Add(item);
                RecordTransaction(item, "Adjustment", item.Quantity, $"Initial stock entry for {equipment.Name}", item.Quantity, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty);
            }

            TempData["ToastMessage"] = "Inventory item added";
            return RedirectToPage(new
            {
                SearchTerm,
                CategoryFilter,
                StatusFilter,
                SortField,
                SortDirection,
                PageIndex
            });
        }

        public IActionResult OnPostUpdateItem()
        {
            if (!CanManageAccess())
            {
                return Forbid();
            }

            if (!ModelState.IsValid)
            {
                ViewData["OpenModal"] = "editItem";
                ResolvePageState();
                return Page();
            }

            if (!SelectedItem.CategoryId.HasValue)
            {
                ModelState.AddModelError("SelectedItem.CategoryId", "Category is required.");
            }

            if (!SelectedItem.SupplierId.HasValue)
            {
                ModelState.AddModelError("SelectedItem.SupplierId", "Supplier is required.");
            }

            if (!ModelState.IsValid)
            {
                ViewData["OpenModal"] = "editItem";
                ResolvePageState();
                return Page();
            }

            var selectedCategoryId = SelectedItem.CategoryId.GetValueOrDefault();
            var selectedSupplierId = SelectedItem.SupplierId.GetValueOrDefault();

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

                if (EquipmentCatalog.Find(SelectedItem.EquipmentId) == null)
                {
                    ModelState.AddModelError("SelectedItem.EquipmentId", "Select an existing equipment item.");
                    ViewData["OpenModal"] = "editItem";
                    ResolvePageState();
                    return Page();
                }

                if (_items.Any(entry => !entry.IsDeleted && entry.Id != item.Id && entry.EquipmentId == SelectedItem.EquipmentId))
                {
                    ModelState.AddModelError("SelectedItem.EquipmentId", "This equipment already has an inventory record.");
                    ViewData["OpenModal"] = "editItem";
                    ResolvePageState();
                    return Page();
                }

                var previousQuantity = item.Quantity;
                item.EquipmentId = SelectedItem.EquipmentId.Trim();
                item.CategoryId = selectedCategoryId;
                item.Quantity = SelectedItem.Quantity;
                item.Unit = SelectedItem.Unit.Trim();
                item.MinimumStockLevel = SelectedItem.MinimumStockLevel;
                item.Cost = SelectedItem.Cost;
                item.SupplierId = selectedSupplierId;
                item.StorageLocation = SelectedItem.StorageLocation.Trim();
                item.Notes = SelectedItem.Notes.Trim();
                item.UpdatedAt = DateTime.Now;

                if (previousQuantity != item.Quantity)
                {
                    var delta = Math.Abs(item.Quantity - previousQuantity);
                    RecordTransaction(item, "Adjustment", delta, "Manual inventory adjustment", item.Quantity, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty);
                }
            }

            TempData["ToastMessage"] = "Inventory item updated";
            return RedirectToPage(new
            {
                SearchTerm,
                CategoryFilter,
                StatusFilter,
                SortField,
                SortDirection,
                PageIndex
            });
        }

        public IActionResult OnPostDeleteItem(string id)
        {
            if (!CanManageAccess())
            {
                return Forbid();
            }

            lock (StoreLock)
            {
                var item = _items.FirstOrDefault(entry => entry.Id == id);
                if (item != null)
                {
                    _items.Remove(item);
                    TempData["ToastMessage"] = "Inventory item deleted";
                }
            }

            return RedirectToPage(new
            {
                SearchTerm,
                CategoryFilter,
                StatusFilter,
                SortField,
                SortDirection,
                PageIndex
            });
        }

        public IActionResult OnPostStockIn()
        {
            if (!CanManageAccess())
            {
                return Forbid();
            }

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
                RecordTransaction(item, "Stock In", StockIn.QuantityAdded, StockIn.Remarks, item.Quantity, StockIn.Supplier, StockIn.ReferenceNumber, string.Empty, string.Empty, string.Empty, StockIn.Date);
            }

            TempData["ToastMessage"] = "Stock in recorded";
            return RedirectToPage(new
            {
                SearchTerm,
                CategoryFilter,
                StatusFilter,
                SortField,
                SortDirection,
                PageIndex
            });
        }

        public IActionResult OnPostStockOut()
        {
            if (!CanManageAccess())
            {
                return Forbid();
            }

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
                RecordTransaction(item, "Stock Out", StockOut.QuantityRemoved, StockOut.Remarks, item.Quantity, string.Empty, string.Empty, StockOut.Purpose, StockOut.IssuedTo, string.Empty, StockOut.Date);
            }

            TempData["ToastMessage"] = "Stock out recorded";
            return RedirectToPage(new
            {
                SearchTerm,
                CategoryFilter,
                StatusFilter,
                SortField,
                SortDirection,
                PageIndex
            });
        }

        public IActionResult OnPostAdjustStock()
        {
            if (!CanManageAccess())
            {
                return Forbid();
            }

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
                RecordTransaction(item, "Adjustment", Math.Abs(previousQuantity - item.Quantity), Adjustment.Remarks, item.Quantity, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, Adjustment.Date);
            }

            TempData["ToastMessage"] = "Inventory adjusted";
            return RedirectToPage(new
            {
                SearchTerm,
                CategoryFilter,
                StatusFilter,
                SortField,
                SortDirection,
                PageIndex
            });
        }

        public IActionResult OnPostAddCategory()
        {
            if (!CanManageAccess())
            {
                return Forbid();
            }

            if (!ModelState.IsValid)
            {
                ViewData["OpenModal"] = "addCategory";
                ResolvePageState();
                return Page();
            }

            lock (StoreLock)
            {
                if (_categories.Any(category => category.Name.Equals(NewCategory.Name, StringComparison.OrdinalIgnoreCase)))
                {
                    ModelState.AddModelError("NewCategory.Name", "Category already exists.");
                    ViewData["OpenModal"] = "addCategory";
                    ResolvePageState();
                    return Page();
                }

                _categories.Add(new InventoryCategory
                {
                    Id = GetNextCategoryId(),
                    Name = NewCategory.Name.Trim(),
                    Description = NewCategory.Description.Trim(),
                    CreatedAt = DateTime.Now,
                    UpdatedAt = DateTime.Now
                });
            }

            TempData["ToastMessage"] = "Category added";
            return RedirectToPage(new
            {
                SearchTerm,
                CategoryFilter,
                StatusFilter,
                SortField,
                SortDirection,
                PageIndex
            });
        }

        public IActionResult OnPostUpdateCategory()
        {
            if (!CanManageAccess())
            {
                return Forbid();
            }

            if (!ModelState.IsValid)
            {
                ViewData["OpenModal"] = "editCategory";
                ResolvePageState();
                return Page();
            }

            lock (StoreLock)
            {
                var category = _categories.FirstOrDefault(entry => entry.Id == SelectedCategory.Id);
                if (category == null)
                {
                    ModelState.AddModelError(string.Empty, "The selected category was not found.");
                    ViewData["OpenModal"] = "editCategory";
                    ResolvePageState();
                    return Page();
                }

                if (_categories.Any(entry => entry.Id != category.Id && entry.Name.Equals(SelectedCategory.Name, StringComparison.OrdinalIgnoreCase)))
                {
                    ModelState.AddModelError("SelectedCategory.Name", "Category already exists.");
                    ViewData["OpenModal"] = "editCategory";
                    ResolvePageState();
                    return Page();
                }

                category.Name = SelectedCategory.Name.Trim();
                category.Description = SelectedCategory.Description.Trim();
                category.UpdatedAt = DateTime.Now;
            }

            TempData["ToastMessage"] = "Category updated";
            return RedirectToPage(new
            {
                SearchTerm,
                CategoryFilter,
                StatusFilter,
                SortField,
                SortDirection,
                PageIndex
            });
        }

        public IActionResult OnPostDeleteCategory(int id)
        {
            if (!CanManageAccess())
            {
                return Forbid();
            }

            lock (StoreLock)
            {
                if (_items.Any(item => !item.IsDeleted && item.CategoryId == id))
                {
                    TempData["ToastMessage"] = "Category is in use and cannot be deleted";
                    return RedirectToPage(new
                    {
                        SearchTerm,
                        CategoryFilter,
                        StatusFilter,
                        SortField,
                        SortDirection,
                        PageIndex
                    });
                }

                var category = _categories.FirstOrDefault(entry => entry.Id == id);
                if (category != null)
                {
                    _categories.Remove(category);
                    TempData["ToastMessage"] = "Category deleted";
                }
            }

            return RedirectToPage(new
            {
                SearchTerm,
                CategoryFilter,
                StatusFilter,
                SortField,
                SortDirection,
                PageIndex
            });
        }

        public IActionResult OnPostAddSupplier()
        {
            if (!CanManageAccess())
            {
                return Forbid();
            }

            if (!ModelState.IsValid)
            {
                ViewData["OpenModal"] = "addSupplier";
                ResolvePageState();
                return Page();
            }

            lock (StoreLock)
            {
                if (_suppliers.Any(supplier => supplier.SupplierName.Equals(NewSupplier.SupplierName, StringComparison.OrdinalIgnoreCase)))
                {
                    ModelState.AddModelError("NewSupplier.SupplierName", "Supplier already exists.");
                    ViewData["OpenModal"] = "addSupplier";
                    ResolvePageState();
                    return Page();
                }

                _suppliers.Add(new InventorySupplier
                {
                    Id = GetNextSupplierId(),
                    SupplierName = NewSupplier.SupplierName.Trim(),
                    ContactPerson = NewSupplier.ContactPerson.Trim(),
                    Phone = NewSupplier.Phone.Trim(),
                    Email = NewSupplier.Email.Trim(),
                    Address = NewSupplier.Address.Trim(),
                    CreatedAt = DateTime.Now,
                    UpdatedAt = DateTime.Now
                });
            }

            TempData["ToastMessage"] = "Supplier added";
            return RedirectToPage(new
            {
                SearchTerm,
                CategoryFilter,
                StatusFilter,
                SortField,
                SortDirection,
                PageIndex
            });
        }

        public IActionResult OnPostUpdateSupplier()
        {
            if (!CanManageAccess())
            {
                return Forbid();
            }

            if (!ModelState.IsValid)
            {
                ViewData["OpenModal"] = "editSupplier";
                ResolvePageState();
                return Page();
            }

            lock (StoreLock)
            {
                var supplier = _suppliers.FirstOrDefault(entry => entry.Id == SelectedSupplier.Id);
                if (supplier == null)
                {
                    ModelState.AddModelError(string.Empty, "The selected supplier was not found.");
                    ViewData["OpenModal"] = "editSupplier";
                    ResolvePageState();
                    return Page();
                }

                if (_suppliers.Any(entry => entry.Id != supplier.Id && entry.SupplierName.Equals(SelectedSupplier.SupplierName, StringComparison.OrdinalIgnoreCase)))
                {
                    ModelState.AddModelError("SelectedSupplier.SupplierName", "Supplier already exists.");
                    ViewData["OpenModal"] = "editSupplier";
                    ResolvePageState();
                    return Page();
                }

                supplier.SupplierName = SelectedSupplier.SupplierName.Trim();
                supplier.ContactPerson = SelectedSupplier.ContactPerson.Trim();
                supplier.Phone = SelectedSupplier.Phone.Trim();
                supplier.Email = SelectedSupplier.Email.Trim();
                supplier.Address = SelectedSupplier.Address.Trim();
                supplier.UpdatedAt = DateTime.Now;
            }

            TempData["ToastMessage"] = "Supplier updated";
            return RedirectToPage(new
            {
                SearchTerm,
                CategoryFilter,
                StatusFilter,
                SortField,
                SortDirection,
                PageIndex
            });
        }

        public IActionResult OnPostDeleteSupplier(int id)
        {
            if (!CanManageAccess())
            {
                return Forbid();
            }

            lock (StoreLock)
            {
                if (_items.Any(item => !item.IsDeleted && item.SupplierId == id))
                {
                    TempData["ToastMessage"] = "Supplier is in use and cannot be deleted";
                    return RedirectToPage(new
                    {
                        SearchTerm,
                        CategoryFilter,
                        StatusFilter,
                        SortField,
                        SortDirection,
                        PageIndex
                    });
                }

                var supplier = _suppliers.FirstOrDefault(entry => entry.Id == id);
                if (supplier != null)
                {
                    _suppliers.Remove(supplier);
                    TempData["ToastMessage"] = "Supplier deleted";
                }
            }

            return RedirectToPage(new
            {
                SearchTerm,
                CategoryFilter,
                StatusFilter,
                SortField,
                SortDirection,
                PageIndex
            });
        }

        public JsonResult OnGetItemDetails(string id)
        {
            var item = GetInventorySnapshot().FirstOrDefault(entry => entry.Id == id);
            return new JsonResult(ToItemDetails(item));
        }

        public JsonResult OnGetCategoryDetails(int id)
        {
            var category = GetCategorySnapshot().FirstOrDefault(entry => entry.Id == id);
            return new JsonResult(category);
        }

        public JsonResult OnGetSupplierDetails(int id)
        {
            var supplier = GetSupplierSnapshot().FirstOrDefault(entry => entry.Id == id);
            return new JsonResult(supplier);
        }

        public IActionResult OnGetExportReport(string type)
        {
            if (!CanViewReportAccess())
            {
                return Forbid();
            }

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
            CategoryList = GetCategorySnapshot();
            SupplierList = GetSupplierSnapshot();

            var allItems = GetInventorySnapshot();
            InventoryOptions = allItems;
            TotalInventoryItems = allItems.Count;
            LowStockCount = allItems.Count(item => item.Status == "Low Stock");
            OutOfStockCount = allItems.Count(item => item.Status == "Out of Stock");
            TotalInventoryValue = allItems.Sum(item => item.TotalValue);

            var filtered = ApplyListingFilters(allItems);
            TotalMatchingItems = filtered.Count;

            TotalPages = Math.Max(1, (int)Math.Ceiling(TotalMatchingItems / (double)PageSize));
            PageIndex = Math.Clamp(PageIndex <= 0 ? 1 : PageIndex, 1, TotalPages);

            InventoryList = filtered
                .Skip((PageIndex - 1) * PageSize)
                .Take(PageSize)
                .ToList();

            RecentActivity = GetTransactionSnapshot()
                .OrderByDescending(entry => entry.TransactionDate)
                .Take(8)
                .ToList();
        }

        private List<InventoryItem> ApplyListingFilters(List<InventoryItem> items)
        {
            var filtered = items.AsEnumerable();

            if (!string.IsNullOrWhiteSpace(SearchTerm))
            {
                filtered = filtered.Where(item =>
                    item.ItemName.Contains(SearchTerm, StringComparison.OrdinalIgnoreCase) ||
                    item.Id.Contains(SearchTerm, StringComparison.OrdinalIgnoreCase) ||
                    item.Brand.Contains(SearchTerm, StringComparison.OrdinalIgnoreCase));
            }

            if (CategoryFilter.HasValue)
            {
                filtered = filtered.Where(item => item.CategoryId == CategoryFilter.Value);
            }

            if (!string.IsNullOrWhiteSpace(StatusFilter) && StatusFilter != "All")
            {
                filtered = filtered.Where(item => item.Status.Equals(StatusFilter, StringComparison.OrdinalIgnoreCase));
            }

            filtered = SortField switch
            {
                "name" => SortDirection == "asc" ? filtered.OrderBy(item => item.ItemName) : filtered.OrderByDescending(item => item.ItemName),
                "category" => SortDirection == "asc" ? filtered.OrderBy(item => item.Category?.Name) : filtered.OrderByDescending(item => item.Category?.Name),
                "quantity" => SortDirection == "asc" ? filtered.OrderBy(item => item.Quantity) : filtered.OrderByDescending(item => item.Quantity),
                "updated" => SortDirection == "asc" ? filtered.OrderBy(item => item.UpdatedAt) : filtered.OrderByDescending(item => item.UpdatedAt),
                _ => SortDirection == "asc" ? filtered.OrderBy(item => item.ItemName) : filtered.OrderByDescending(item => item.ItemName)
            };

            return filtered.ToList();
        }

        private static List<InventoryItem> GetInventorySnapshot()
        {
            lock (StoreLock)
            {
                return _items
                    .Where(item => !item.IsDeleted)
                    .Select(CloneItem)
                    .Select(AttachLookups)
                    .ToList();
            }
        }

        private static List<InventoryCategory> GetCategorySnapshot()
        {
            lock (StoreLock)
            {
                return _categories
                    .Select(category => new InventoryCategory
                    {
                        Id = category.Id,
                        Name = category.Name,
                        Description = category.Description,
                        IsActive = category.IsActive,
                        CreatedAt = category.CreatedAt,
                        UpdatedAt = category.UpdatedAt
                    })
                    .OrderBy(category => category.Name)
                    .ToList();
            }
        }

        private static List<InventorySupplier> GetSupplierSnapshot()
        {
            lock (StoreLock)
            {
                return _suppliers
                    .Select(supplier => new InventorySupplier
                    {
                        Id = supplier.Id,
                        SupplierName = supplier.SupplierName,
                        ContactPerson = supplier.ContactPerson,
                        Phone = supplier.Phone,
                        Email = supplier.Email,
                        Address = supplier.Address,
                        IsActive = supplier.IsActive,
                        CreatedAt = supplier.CreatedAt,
                        UpdatedAt = supplier.UpdatedAt
                    })
                    .OrderBy(supplier => supplier.SupplierName)
                    .ToList();
            }
        }

        private static List<InventoryTransaction> GetTransactionSnapshot()
        {
            lock (StoreLock)
            {
                return _transactions
                    .Select(transaction => new InventoryTransaction
                    {
                        Id = transaction.Id,
                        InventoryItemId = transaction.InventoryItemId,
                        ItemName = transaction.ItemName,
                        Type = transaction.Type,
                        Quantity = transaction.Quantity,
                        TransactionDate = transaction.TransactionDate,
                        UserName = transaction.UserName,
                        SupplierName = transaction.SupplierName,
                        ReferenceNumber = transaction.ReferenceNumber,
                        Purpose = transaction.Purpose,
                        IssuedTo = transaction.IssuedTo,
                        Remarks = transaction.Remarks,
                        BalanceAfter = transaction.BalanceAfter
                    })
                    .ToList();
            }
        }

        private static InventoryItem CloneItem(InventoryItem item)
        {
            return new InventoryItem
            {
                Id = item.Id,
                EquipmentId = item.EquipmentId,
                CategoryId = item.CategoryId,
                Quantity = item.Quantity,
                Unit = item.Unit,
                MinimumStockLevel = item.MinimumStockLevel,
                Cost = item.Cost,
                SupplierId = item.SupplierId,
                StorageLocation = item.StorageLocation,
                Notes = item.Notes,
                IsDeleted = item.IsDeleted,
                CreatedAt = item.CreatedAt,
                UpdatedAt = item.UpdatedAt,
                DeletedAt = item.DeletedAt
            };
        }

        private static InventoryItem AttachLookups(InventoryItem item)
        {
            item.Category = _categories.FirstOrDefault(category => category.Id == item.CategoryId);
            item.Supplier = _suppliers.FirstOrDefault(supplier => supplier.Id == item.SupplierId);
            item.Equipment = EquipmentCatalog.Find(item.EquipmentId);
            return item;
        }

        private static object ToItemDetails(InventoryItem? item)
        {
            if (item == null)
            {
                return new { };
            }

            return new
            {
                id = item.Id,
                equipmentId = item.EquipmentId,
                itemName = item.ItemName,
                categoryId = item.CategoryId,
                categoryName = item.Category?.Name ?? string.Empty,
                brand = item.Brand,
                description = item.Description,
                quantity = item.Quantity,
                unit = item.Unit,
                minimumStockLevel = item.MinimumStockLevel,
                cost = item.Cost,
                supplierId = item.SupplierId,
                supplierName = item.Supplier?.SupplierName ?? string.Empty,
                storageLocation = item.StorageLocation,
                notes = item.Notes,
                status = item.Status,
                totalValue = item.TotalValue,
                updatedAt = item.UpdatedAt.ToString("MMM dd, yyyy")
            };
        }

        private static string GenerateItemId()
        {
            var maxId = _items
                .Select(item => item.Id.Replace("INV-", string.Empty))
                .Where(value => value.Length == 6 && int.TryParse(value, out _))
                .Select(int.Parse)
                .DefaultIfEmpty(0)
                .Max();

            return $"INV-{maxId + 1:D6}";
        }

        private static int GetNextCategoryId()
        {
            return _categories.Select(category => category.Id).DefaultIfEmpty(0).Max() + 1;
        }

        private static int GetNextSupplierId()
        {
            return _suppliers.Select(supplier => supplier.Id).DefaultIfEmpty(0).Max() + 1;
        }

        private static long GetNextTransactionId()
        {
            return _transactions.Select(transaction => transaction.Id).DefaultIfEmpty(0).Max() + 1;
        }

        private void RecordTransaction(
            InventoryItem item,
            string type,
            int quantity,
            string remarks,
            int balanceAfter,
            string supplierName,
            string referenceNumber,
            string purpose,
            string issuedTo,
            string userName,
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
                UserName = string.IsNullOrWhiteSpace(userName) ? (User.Identity?.Name ?? "System") : userName,
                SupplierName = supplierName,
                ReferenceNumber = referenceNumber,
                Purpose = purpose,
                IssuedTo = issuedTo,
                Remarks = remarks,
                BalanceAfter = balanceAfter
            });
        }

        private bool CanManageAccess()
        {
            if (User?.Identity?.IsAuthenticated != true)
            {
                return true;
            }

            return User.IsInRole("Admin") || User.IsInRole("Manager");
        }

        private bool CanViewReportAccess()
        {
            if (User?.Identity?.IsAuthenticated != true)
            {
                return true;
            }

            return User.IsInRole("Admin") || User.IsInRole("Manager") || User.IsInRole("Supervisor") || User.IsInRole("Viewer");
        }

        private string BuildInventoryCsv(string title, IEnumerable<InventoryItem> items)
        {
            var builder = new StringBuilder();
            builder.AppendLine(title);
            builder.AppendLine("Item ID,Item Name,Category,Brand,Quantity,Unit,Minimum Stock Level,Supplier,Status,Cost,Total Value,Last Updated");

            foreach (var item in items)
            {
                builder.AppendLine(string.Join(",",
                    Csv(item.Id),
                    Csv(item.ItemName),
                    Csv(item.Category?.Name ?? string.Empty),
                    Csv(item.Brand),
                    item.Quantity,
                    Csv(item.Unit),
                    item.MinimumStockLevel,
                    Csv(item.Supplier?.SupplierName ?? string.Empty),
                    Csv(item.Status),
                    item.Cost.ToString(CultureInfo.InvariantCulture),
                    item.TotalValue.ToString(CultureInfo.InvariantCulture),
                    Csv(item.UpdatedAt.ToString("yyyy-MM-dd HH:mm"))
                ));
            }

            return builder.ToString();
        }

        private string BuildTransactionCsv()
        {
            var builder = new StringBuilder();
            builder.AppendLine("Inventory Stock Movement Report");
            builder.AppendLine("Date,Item ID,Item Name,Type,Quantity,User,Supplier,Reference Number,Purpose,Issued To,Remarks,Balance After");

            foreach (var transaction in GetTransactionSnapshot().OrderByDescending(entry => entry.TransactionDate))
            {
                builder.AppendLine(string.Join(",",
                    Csv(transaction.TransactionDate.ToString("yyyy-MM-dd HH:mm")),
                    Csv(transaction.InventoryItemId),
                    Csv(transaction.ItemName),
                    Csv(transaction.Type),
                    transaction.Quantity,
                    Csv(transaction.UserName),
                    Csv(transaction.SupplierName),
                    Csv(transaction.ReferenceNumber),
                    Csv(transaction.Purpose),
                    Csv(transaction.IssuedTo),
                    Csv(transaction.Remarks),
                    transaction.BalanceAfter
                ));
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
            builder.AppendLine($"Total Value,{inventory.Sum(item => item.TotalValue).ToString(CultureInfo.InvariantCulture)}");
            builder.AppendLine($"Categories,{GetCategorySnapshot().Count}");
            builder.AppendLine($"Suppliers,{GetSupplierSnapshot().Count}");
            builder.AppendLine($"Transactions,{GetTransactionSnapshot().Count}");
            return builder.ToString();
        }

        private static string Csv(string value)
        {
            var escaped = value.Replace("\"", "\"\"");
            return $"\"{escaped}\"";
        }
    }
}
