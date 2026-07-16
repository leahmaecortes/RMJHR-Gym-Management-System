using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace RJHMR_Gym_Management_System.Pages;

// Compatibility endpoint for the original /Inventory route. The persistent
// implementation lives at /InventoryManagement; keeping this redirect avoids
// exposing the retired in-memory mock page to bookmarks or old links.
public class InventoryModel : PageModel
{
    [BindProperty(SupportsGet = true)]
    public string SearchTerm { get; set; } = string.Empty;

    public int TotalItems => 0;
    public int LowStockCount => 0;
    public List<InventoryItem> InventoryList { get; set; } = new();

    [BindProperty]
    public InventoryItem NewEquipment { get; set; } = new();

    [BindProperty]
    public InventoryItem SelectedEquipment { get; set; } = new();

    public IActionResult OnGet() => RedirectToPage("/InventoryManagement", new { SearchTerm });
    public IActionResult OnPostAddEquipment() => RedirectToPage("/InventoryManagement");
    public IActionResult OnPostDelete(string id) => RedirectToPage("/InventoryManagement");
    public IActionResult OnGetEquipmentDetails(string id) => RedirectToPage("/InventoryManagement");
    public IActionResult OnPostUpdateEquipment() => RedirectToPage("/InventoryManagement");

    public class InventoryItem
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public int Quantity { get; set; }
        public int LowStockThreshold { get; set; }
        public bool IsLowStock => Quantity <= LowStockThreshold;
    }
}
