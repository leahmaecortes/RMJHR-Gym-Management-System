using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System.Collections.Generic;
using System.Linq;

namespace RMJHR_Gym_Management_System.Pages
{
    public class InventoryModel : PageModel
    {
        // View metrics - Calculated dynamically from the live list
        public int TotalItems => InventoryList.Count;
        public int LowStockCount => InventoryList.Count(i => i.IsLowStock);

        // Filters and Search Bindings
        [BindProperty(SupportsGet = true)]
        public string SearchTerm { get; set; } = string.Empty;

        [BindProperty(SupportsGet = true)]
        public string ConditionFilter { get; set; } = "All Conditions";

        // FIX: Added the missing binding property for the HTML modal form elements
        [BindProperty]
        public InventoryItem NewEquipment { get; set; } = new();

        public List<InventoryItem> InventoryList { get; set; } = new();

        // Temporary static list to mimic database state across page reloads
        private static List<InventoryItem> _dbMockData = new()
        {
            new() { Id = "EQP-07777971", Name = "Treadmill", Quantity = 5, Condition = "Good", LowStockThreshold = 2 },
            new() { Id = "EQP-000001", Name = "Dumbbells (10kg pair)", Quantity = 8, Condition = "Good", LowStockThreshold = 2 },
            new() { Id = "EQP-000002", Name = "Bench Press", Quantity = 3, Condition = "Good", LowStockThreshold = 2 },
            new() { Id = "EQP-000003", Name = "Yoga Mat", Quantity = 1, Condition = "Good", LowStockThreshold = 2 },
            new() { Id = "EQP-000004", Name = "Leg Press Machine", Quantity = 1, Condition = "Needs Repair", LowStockThreshold = 2 },
            new() { Id = "EQP-000005", Name = "Resistance Bands", Quantity = 2, Condition = "Good", LowStockThreshold = 2 },
            new() { Id = "EQP-000006", Name = "Cable Machine", Quantity = 2, Condition = "Good", LowStockThreshold = 3 }
        };

        public void OnGet()
        {
            var rawData = _dbMockData;

            // Dynamic search filtering
            if (!string.IsNullOrEmpty(SearchTerm))
            {
                rawData = rawData.Where(i => i.Name.Contains(SearchTerm, System.StringComparison.OrdinalIgnoreCase) ||
                                             i.Id.Contains(SearchTerm, System.StringComparison.OrdinalIgnoreCase)).ToList();
            }

            // Dynamic condition filtering
            if (!string.IsNullOrEmpty(ConditionFilter) && ConditionFilter != "All Conditions")
            {
                rawData = rawData.Where(i => i.Condition.Equals(ConditionFilter, System.StringComparison.OrdinalIgnoreCase)).ToList();
            }

            InventoryList = rawData;
        }

        // Action handler to add new records from the modal popup form
        public IActionResult OnPostAddEquipment()
        {
            if (string.IsNullOrWhiteSpace(NewEquipment.Name))
            {
                return RedirectToPage();
            }

            // Auto generate next incremental ID sequence
            int nextIdNum = _dbMockData.Count + 1;
            NewEquipment.Id = $"EQP-{nextIdNum:D6}";

            _dbMockData.Add(NewEquipment);

            // Sets the TempData notification popup banner flag
            TempData["ToastNotification"] = "Equipment added";

            return RedirectToPage();
        }

        // Action handler to remove records via the trash icon button
        public IActionResult OnPostDelete(string id)
        {
            var item = _dbMockData.FirstOrDefault(i => i.Id == id);
            if (item != null)
            {
                _dbMockData.Remove(item);
                TempData["ToastNotification"] = "Equipment deleted";
            }
            return RedirectToPage();
        }
    }

    public class InventoryItem
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public int Quantity { get; set; } = 1;
        public int LowStockThreshold { get; set; } = 2; // Matches form inputs field 
        public string Condition { get; set; } = "Good"; // Good, Needs Repair
        public string? Notes { get; set; }

        // Evaluation helper check for conditional badge text styles
        public bool IsLowStock => Quantity <= LowStockThreshold;
    }
}