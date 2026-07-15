using RJHMR_Gym_Management_System.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace RJHMR_Gym_Management_System.Pages
{
    public class EquipmentModel : PageModel
    {
        [BindProperty(SupportsGet = true)]
        public string? SearchTerm { get; set; } = string.Empty;

        [BindProperty(SupportsGet = true)]
        public string ConditionFilter { get; set; } = "All";

        [BindProperty]
        public Equipment NewEquipment { get; set; } = new() { Condition = string.Empty };

        [BindProperty]
        public Equipment SelectedEquipment { get; set; } = new();

        public List<Equipment> EquipmentList { get; set; } = new();

        public int TotalEquipment { get; private set; }
        public int GoodConditionCount { get; private set; }
        public int UnderMaintenanceCount { get; private set; }
        public int DamagedCount { get; private set; }

        public void OnGet()
        {
            var allEquipment = EquipmentCatalog.GetSnapshot();
            EquipmentList = ApplyFilters(allEquipment);
            UpdateStatistics(EquipmentList);
        }

        public IActionResult OnPostAddEquipment()
        {
            ModelState.Clear();

            var name = NewEquipment.Name?.Trim() ?? string.Empty;
            var condition = NewEquipment.Condition?.Trim() ?? string.Empty;

            if (string.IsNullOrWhiteSpace(name))
            {
                ModelState.AddModelError("NewEquipment.Name", "Equipment Name is required.");
            }

            if (condition is not ("Good" or "Under Maintenance" or "Damaged"))
            {
                ModelState.AddModelError("NewEquipment.Condition", "Select a valid equipment condition.");
            }

            if (!string.IsNullOrWhiteSpace(name) && EquipmentCatalog.NameExists(name))
            {
                ModelState.AddModelError("NewEquipment.Name", "An equipment item with this name already exists.");
            }

            if (!ModelState.IsValid)
            {
                return new JsonResult(new
                {
                    success = false,
                    errors = GetValidationErrors()
                });
            }

            try
            {
                NewEquipment.Id = EquipmentCatalog.GenerateNextId();
                NewEquipment.Name = name;
                NewEquipment.Condition = condition;
                if (!EquipmentCatalog.Add(NewEquipment))
                {
                    ModelState.AddModelError("NewEquipment.Name", "An equipment item with this name already exists.");
                    return new JsonResult(new
                    {
                        success = false,
                        errors = GetValidationErrors()
                    });
                }

                var allEquipment = EquipmentCatalog.GetSnapshot();
                var filteredEquipment = ApplyFilters(allEquipment);
                return new JsonResult(new
                {
                    success = true,
                    message = "Equipment added successfully.",
                    items = filteredEquipment,
                    statistics = CreateStatistics(filteredEquipment)
                });
            }
            catch
            {
                return new JsonResult(new
                {
                    success = false,
                    errors = new Dictionary<string, string[]>
                    {
                        [string.Empty] = new[] { "The equipment could not be saved. Please try again." }
                    }
                });
            }
        }

        public JsonResult OnGetEquipmentData()
        {
            var allEquipment = EquipmentCatalog.GetSnapshot();
            var filteredEquipment = ApplyFilters(allEquipment);
            return new JsonResult(new
            {
                items = filteredEquipment,
                statistics = CreateStatistics(filteredEquipment)
            });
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

        private void UpdateStatistics(List<Equipment> allEquipment)
        {
            var statistics = CreateStatistics(allEquipment);
            TotalEquipment = statistics.TotalEquipment;
            GoodConditionCount = statistics.GoodConditionCount;
            UnderMaintenanceCount = statistics.UnderMaintenanceCount;
            DamagedCount = statistics.DamagedCount;
        }

        private static EquipmentStatistics CreateStatistics(List<Equipment> allEquipment)
        {
            return new EquipmentStatistics
            {
                TotalEquipment = allEquipment.Count,
                GoodConditionCount = allEquipment.Count(item => item.Condition == "Good"),
                UnderMaintenanceCount = allEquipment.Count(item => item.Condition == "Under Maintenance"),
                DamagedCount = allEquipment.Count(item => item.Condition == "Damaged")
            };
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

        private List<Equipment> ApplyFilters(List<Equipment> items)
        {
            var filtered = items.AsEnumerable();

            if (!string.IsNullOrWhiteSpace(SearchTerm))
            {
                filtered = filtered.Where(item =>
                    item.Name.Contains(SearchTerm!, StringComparison.OrdinalIgnoreCase) ||
                    item.Id.Contains(SearchTerm!, StringComparison.OrdinalIgnoreCase));
            }

            if (!string.IsNullOrWhiteSpace(ConditionFilter) && ConditionFilter != "All")
            {
                filtered = filtered.Where(item => item.Condition.Equals(ConditionFilter, StringComparison.OrdinalIgnoreCase));
            }

            return filtered
                .OrderByDescending(item => GetEquipmentNumber(item.Id))
                .ToList();
        }

        private static int GetEquipmentNumber(string id)
        {
            var prefixLength = id.StartsWith("EQ-", StringComparison.OrdinalIgnoreCase) ? 3 :
                id.StartsWith("EQP-", StringComparison.OrdinalIgnoreCase) ? 4 : 0;

            return prefixLength > 0 && int.TryParse(id[prefixLength..], out var number) ? number : 0;
        }

        private sealed class EquipmentStatistics
        {
            public int TotalEquipment { get; set; }
            public int GoodConditionCount { get; set; }
            public int UnderMaintenanceCount { get; set; }
            public int DamagedCount { get; set; }
        }
    }
}
