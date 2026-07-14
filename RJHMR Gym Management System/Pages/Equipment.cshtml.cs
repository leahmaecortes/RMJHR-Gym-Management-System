using GymManagement.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace RJHMR_Gym_Management_System.Pages
{
    public class EquipmentModel : PageModel
    {
        [BindProperty(SupportsGet = true)]
        public string SearchTerm { get; set; } = string.Empty;

        [BindProperty(SupportsGet = true)]
        public string ConditionFilter { get; set; } = "All";

        [BindProperty]
        public Equipment NewEquipment { get; set; } = new();

        [BindProperty]
        public Equipment SelectedEquipment { get; set; } = new();

        public List<Equipment> EquipmentList { get; set; } = new();

        public int TotalEquipment => EquipmentList.Count;
        public int GoodConditionCount => EquipmentList.Count(item => item.Condition == "Good");
        public int NeedsRepairCount => EquipmentList.Count(item => item.Condition == "Needs Repair");
        public int DamagedCount => EquipmentList.Count(item => item.Condition == "Damaged");

        public void OnGet()
        {
            EquipmentList = ApplyFilters(EquipmentCatalog.GetSnapshot());
        }

        public IActionResult OnPostAddEquipment()
        {
            if (!ModelState.IsValid || string.IsNullOrWhiteSpace(NewEquipment.Name))
            {
                TempData["ToastMessage"] = "Please fill out the required equipment fields.";
                return RedirectToPage(new { SearchTerm, ConditionFilter });
            }

            NewEquipment.Id = EquipmentCatalog.GenerateNextId();
            NewEquipment.Name = NewEquipment.Name.Trim();
            NewEquipment.Condition = NewEquipment.Condition.Trim();
            EquipmentCatalog.Add(NewEquipment);

            TempData["ToastMessage"] = "Equipment added";
            return RedirectToPage(new { SearchTerm, ConditionFilter });
        }

        public IActionResult OnPostUpdateEquipment()
        {
            if (!ModelState.IsValid || string.IsNullOrWhiteSpace(SelectedEquipment.Id) || string.IsNullOrWhiteSpace(SelectedEquipment.Name))
            {
                TempData["ToastMessage"] = "Unable to update equipment.";
                return RedirectToPage(new { SearchTerm, ConditionFilter });
            }

            SelectedEquipment.Name = SelectedEquipment.Name.Trim();
            SelectedEquipment.Condition = SelectedEquipment.Condition.Trim();
            EquipmentCatalog.Update(SelectedEquipment);

            TempData["ToastMessage"] = "Equipment updated";
            return RedirectToPage(new { SearchTerm, ConditionFilter });
        }

        public IActionResult OnPostDelete(string id)
        {
            if (InventoryManagementModel.IsEquipmentReferenced(id))
            {
                TempData["ToastMessage"] = "Equipment cannot be deleted while it has an inventory record.";
                return RedirectToPage(new { SearchTerm, ConditionFilter });
            }

            if (EquipmentCatalog.Delete(id))
            {
                TempData["ToastMessage"] = "Equipment deleted";
            }

            return RedirectToPage(new { SearchTerm, ConditionFilter });
        }

        public JsonResult OnGetEquipmentDetails(string id)
        {
            return new JsonResult(EquipmentCatalog.Find(id));
        }

        private List<Equipment> ApplyFilters(List<Equipment> items)
        {
            var filtered = items.AsEnumerable();

            if (!string.IsNullOrWhiteSpace(SearchTerm))
            {
                filtered = filtered.Where(item =>
                    item.Name.Contains(SearchTerm, StringComparison.OrdinalIgnoreCase) ||
                    item.Id.Contains(SearchTerm, StringComparison.OrdinalIgnoreCase));
            }

            if (!string.IsNullOrWhiteSpace(ConditionFilter) && ConditionFilter != "All")
            {
                filtered = filtered.Where(item => item.Condition.Equals(ConditionFilter, StringComparison.OrdinalIgnoreCase));
            }

            return filtered
                .OrderBy(item => item.Condition)
                .ThenBy(item => item.Name)
                .ToList();
        }
    }
}
