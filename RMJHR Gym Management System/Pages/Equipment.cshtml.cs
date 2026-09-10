using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System.Security.Claims;
using RMJHR_Gym_Management_System.Models;
using RMJHR_Gym_Management_System.Services;

namespace RMJHR_Gym_Management_System.Pages;

// Handles equipment management operations and page state
public class EquipmentModel : PageModel
{
    private readonly IEquipmentService _equipmentService;

    // Injects equipment service for equipment operations
    public EquipmentModel(IEquipmentService equipmentService) => _equipmentService = equipmentService;

    // Search and edit filters
    [BindProperty(SupportsGet = true)]
    public string SearchTerm { get; set; } = string.Empty;

    [BindProperty(SupportsGet = true)]
    public string? EditId { get; set; }

    // Form models for creating and updating equipment
    [BindProperty]
    public EquipmentCreateForm NewEquipment { get; set; } = new();

    [BindProperty]
    public EquipmentEditForm SelectedEquipment { get; set; } = new();

    // Equipment data and statistics displayed on the page
    public IReadOnlyList<Equipment> EquipmentList { get; private set; } = Array.Empty<Equipment>();
    public IReadOnlyList<EquipmentCategory> Categories { get; private set; } = Array.Empty<EquipmentCategory>();
    public IReadOnlyList<EquipmentCategorySummary> CategoryList { get; private set; } = Array.Empty<EquipmentCategorySummary>();
    public int TotalEquipment { get; private set; }
    public int TotalQuantity { get; private set; }
    public int AvailableQuantity { get; private set; }
    public int UnderRepairQuantity { get; private set; }
    public int DamagedQuantity { get; private set; }
    public int BrokenQuantity { get; private set; }

    public void OnGet() => ResolvePageState();

    // Adds a new equipment record after validation
    public IActionResult OnPostAddEquipment()
    {
        if (!CanUpdateEquipmentStatus()) return Forbid();

        RemoveUnrelatedModelStateErrors("NewEquipment");
        var name = NewEquipment.EquipmentName?.Trim() ?? string.Empty;
        var description = NormalizeOptionalDescription(NewEquipment.Description);
        var categoryId = NewEquipment.CategoryId;

        if (string.IsNullOrWhiteSpace(name)) ModelState.AddModelError("NewEquipment.EquipmentName", "Equipment Name is required.");
        if (description?.Length > 200) ModelState.AddModelError("NewEquipment.Description", "Description cannot exceed 200 characters.");
        if (!_equipmentService.GetActiveCategories().Any(category => category.CategoryId == categoryId))
            ModelState.AddModelError("NewEquipment.CategoryId", "Please select an active equipment category.");
        if (ModelState.IsValid && _equipmentService.EquipmentExists(name, description, categoryId))
            ModelState.AddModelError("NewEquipment.EquipmentName", "An equipment item with this name, description, and category already exists.");

        if (!ModelState.IsValid) return Failure(GetValidationErrors());

        var result = _equipmentService.Add(name, description, categoryId, OperatorRole(), OperatorUserId());
        return result.Success ? DataResponse(true, result.Message) : Failure(new Dictionary<string, string[]> { [string.Empty] = [result.Message] });
    }

    // Adds a new equipment category
    public IActionResult OnPostAddCategory(string categoryName)
    {
        if (!CanUpdateEquipmentStatus()) return Forbid();

        var result = _equipmentService.AddCategory(categoryName);
        return result.Success
            ? CategoryResponse(true, result.Message, result.Category)
            : Failure(new Dictionary<string, string[]> { ["CategoryName"] = [result.Message] });
    }

    // Updates an existing equipment category
    public IActionResult OnPostUpdateCategory(int categoryId, string categoryName)
    {
        if (!CanUpdateEquipmentStatus()) return Forbid();

        var result = _equipmentService.UpdateCategory(categoryId, categoryName);
        return result.Success
            ? CategoryResponse(true, result.Message, result.Category)
            : Failure(new Dictionary<string, string[]> { ["CategoryName"] = [result.Message] });
    }

    // Deletes an equipment category
    public IActionResult OnPostDeleteCategory(int categoryId)
    {
        if (!CanUpdateEquipmentStatus()) return Forbid();

        var result = _equipmentService.DeleteCategory(categoryId);
        return result.Success
            ? CategoryResponse(true, result.Message, result.Category)
            : Failure(new Dictionary<string, string[]> { [string.Empty] = [result.Message] });
    }

    // Returns equipment data for frontend requests
    public JsonResult OnGetEquipmentData() => DataResponse();

    // Updates existing equipment information
    public IActionResult OnPostUpdateEquipment()
    {
        if (!CanUpdateEquipmentStatus()) return Forbid();

        RemoveUnrelatedModelStateErrors("SelectedEquipment");
        var id = SelectedEquipment.EquipmentId?.Trim() ?? string.Empty;
        var name = SelectedEquipment.EquipmentName?.Trim() ?? string.Empty;
        var description = NormalizeOptionalDescription(SelectedEquipment.Description);
        var categoryId = SelectedEquipment.CategoryId;

        if (string.IsNullOrWhiteSpace(id)) ModelState.AddModelError("SelectedEquipment.EquipmentId", "Equipment ID is required.");
        if (string.IsNullOrWhiteSpace(name)) ModelState.AddModelError("SelectedEquipment.EquipmentName", "Equipment Name is required.");
        if (description?.Length > 200) ModelState.AddModelError("SelectedEquipment.Description", "Description cannot exceed 200 characters.");
        if (!_equipmentService.GetActiveCategories().Any(category => category.CategoryId == categoryId))
            ModelState.AddModelError("SelectedEquipment.CategoryId", "Please select an active equipment category.");
        if (ModelState.IsValid && _equipmentService.EquipmentExists(name, description, categoryId, id))
            ModelState.AddModelError("SelectedEquipment.EquipmentName", "An equipment item with this name, description, and category already exists.");
        if (!ModelState.IsValid) return Failure(GetValidationErrors());

        var existing = _equipmentService.GetById(id);
        if (existing is null) return Failure(new Dictionary<string, string[]> { [string.Empty] = ["The selected equipment was not found."] });
        var result = _equipmentService.Update(id, name, description, categoryId, existing.TotalQuantity);
        return result.Success ? DataResponse(true, result.Message, id) : Failure(new Dictionary<string, string[]> { [string.Empty] = [result.Message] });
    }

    // Deletes an equipment record
    public IActionResult OnPostDelete(string id)
    {
        if (!CanUpdateEquipmentStatus()) return Forbid();

        var result = _equipmentService.Delete(id);
        return result.Success ? DataResponse(true, result.Message) : Failure(new Dictionary<string, string[]> { [string.Empty] = [result.Message] });
    }

    // Sends equipment for repair
    public IActionResult OnPostSendToRepair(string equipmentId, int quantity, string? remarks)
        => CanUpdateEquipmentStatus()
            ? RepairResponse(_equipmentService.SendToRepair(equipmentId?.Trim() ?? string.Empty, quantity, remarks, OperatorRole(), OperatorUserId()))
            : Forbid();

    // Marks repaired equipment as available
    public IActionResult OnPostMarkAsRepaired(string equipmentId, int quantity, string? remarks)
        => CanUpdateEquipmentStatus()
            ? RepairResponse(_equipmentService.MarkAsRepaired(equipmentId?.Trim() ?? string.Empty, quantity, remarks, OperatorRole(), OperatorUserId()))
            : Forbid();

    // Returns detailed equipment information
    public JsonResult OnGetEquipmentDetails(string equipmentId) => new(ToEquipment(_equipmentService.GetById(equipmentId)));

    private IActionResult RepairResponse(EquipmentOperationResult result) => result.Success
        ? DataResponse(true, result.Message, result.Equipment?.EquipmentId)
        : new JsonResult(new
        {
            success = false,
            message = result.Message,
            errors = new Dictionary<string, string[]> { ["Quantity"] = [result.Message] }
        });

    // Loads equipment records and summary statistics
    private void ResolvePageState()
    {
        var equipmentData = _equipmentService.GetEquipmentManagementData(SearchTerm);
        Categories = _equipmentService.GetActiveCategories();
        CategoryList = _equipmentService.GetCategories();
        EquipmentList = equipmentData.Items;
        TotalEquipment = equipmentData.TotalEquipment;
        TotalQuantity = equipmentData.TotalQuantity;
        AvailableQuantity = equipmentData.AvailableQuantity;
        UnderRepairQuantity = equipmentData.UnderRepairQuantity;
        DamagedQuantity = equipmentData.DamagedQuantity;
        BrokenQuantity = equipmentData.BrokenQuantity;
    }

    // Creates response data for frontend updates
    private JsonResult DataResponse(bool success = true, string? message = null, string? selectedId = null)
    {
        var equipmentData = _equipmentService.GetEquipmentManagementData(SearchTerm);
        return new JsonResult(new
        {
            success,
            message,
            equipment = selectedId is null ? null : ToEquipment(_equipmentService.GetById(selectedId)),
            items = equipmentData.Items.Select(ToEquipment),
            statistics = new
            {
                totalEquipment = equipmentData.TotalEquipment,
                totalQuantity = equipmentData.TotalQuantity,
                availableQuantity = equipmentData.AvailableQuantity,
                underRepairQuantity = equipmentData.UnderRepairQuantity,
                damagedQuantity = equipmentData.DamagedQuantity,
                brokenQuantity = equipmentData.BrokenQuantity
            },
            categories = _equipmentService.GetCategories().Select(ToCategory)
        });
    }

    // Returns validation errors in frontend-friendly format
    private JsonResult Failure(Dictionary<string, string[]> errors) => new(new { success = false, errors });

    private JsonResult CategoryResponse(bool success, string message, EquipmentCategory? category) => new(new
    {
        success,
        message,
        category = ToCategory(category),
        categories = _equipmentService.GetCategories().Select(ToCategory)
    });

    private Dictionary<string, string[]> GetValidationErrors() => ModelState
        .Where(item => item.Value?.Errors.Count > 0)
        .ToDictionary(item => item.Key, item => item.Value!.Errors
            .Select(error => string.IsNullOrWhiteSpace(error.ErrorMessage) ? "The value is invalid." : error.ErrorMessage)
            .ToArray());

    // Removes validation errors unrelated to the current form
    private void RemoveUnrelatedModelStateErrors(string propertyPrefix)
    {
        foreach (var key in ModelState.Keys
                     .Where(key => !key.Equals(propertyPrefix, StringComparison.OrdinalIgnoreCase) &&
                                   !key.StartsWith(propertyPrefix + ".", StringComparison.OrdinalIgnoreCase))
                     .ToList())
            ModelState.Remove(key);
    }

    private static object? ToEquipment(Equipment? item) => item is null ? null : new
    {
        equipmentId = item.EquipmentId,
        equipmentName = item.EquipmentName,
        description = item.Description,
        categoryId = item.CategoryId,
        categoryName = item.Category.CategoryName,
        totalQuantity = item.TotalQuantity,
        availableQuantity = item.AvailableQuantity,
        underRepairQuantity = item.UnderRepairQuantity,
        damagedQuantity = item.DamagedQuantity,
        brokenQuantity = item.BrokenQuantity
    };

    private static object? ToCategory(EquipmentCategory? category) => category is null ? null : new
    {
        categoryId = category.CategoryId,
        categoryName = category.CategoryName,
        equipmentCount = 0
    };

    private static object ToCategory(EquipmentCategorySummary category) => new
    {
        categoryId = category.CategoryId,
        categoryName = category.CategoryName,
        equipmentCount = category.EquipmentCount
    };

    // Cleans optional text values before saving
    private static string? NormalizeOptionalDescription(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrWhiteSpace(trimmed) ? null : trimmed;
    }

    private bool CanUpdateEquipmentStatus() => AppPermissions.CanManageInventory(User);

    private string OperatorRole() => AppRoles.Label(User.FindFirstValue(ClaimTypes.Role));

    private int? OperatorUserId() =>
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId) ? userId : null;
}
