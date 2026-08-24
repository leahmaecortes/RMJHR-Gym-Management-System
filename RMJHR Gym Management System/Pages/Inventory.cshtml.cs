using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace RMJHR_Gym_Management_System.Pages;

// Redirects old inventory routes to the updated inventory management page
public class InventoryModel : PageModel
{
    // Keeps search value when redirecting
    [BindProperty(SupportsGet = true)]
    public string SearchTerm { get; set; } = string.Empty;

    // Legacy properties kept for route compatibility
    public int TotalItems => 0;
    public int LowStockCount => 0;
    public List<InventoryItem> InventoryList { get; set; } = new();

    // Legacy form properties kept for compatibility
    [BindProperty]
    public InventoryItem NewEquipment { get; set; } = new();

    [BindProperty]
    public InventoryItem SelectedEquipment { get; set; } = new();

    // Redirects all inventory actions to the active inventory management page
    public IActionResult OnGet() => RedirectToPage("/InventoryManagement", new { SearchTerm });
    public IActionResult OnPostAddEquipment() => RedirectToPage("/InventoryManagement");
    public IActionResult OnPostDelete(string id) => RedirectToPage("/InventoryManagement");
    public IActionResult OnGetEquipmentDetails(string id) => RedirectToPage("/InventoryManagement");
    public IActionResult OnPostUpdateEquipment() => RedirectToPage("/InventoryManagement");

    // Legacy inventory item model for compatibility only
    public class InventoryItem
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public int Quantity { get; set; }
        public int LowStockThreshold { get; set; }
        public bool IsLowStock => Quantity <= LowStockThreshold;
    }
}
