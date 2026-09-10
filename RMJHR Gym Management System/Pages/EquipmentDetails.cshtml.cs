using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System.Security.Claims;
using RMJHR_Gym_Management_System.Models;
using RMJHR_Gym_Management_System.Services;

namespace RMJHR_Gym_Management_System.Pages;

// Handles equipment details and repair status updates
public class EquipmentDetailsModel : PageModel
{
    private readonly IEquipmentService _equipmentService;

    public EquipmentDetailsModel(IEquipmentService equipmentService) => _equipmentService = equipmentService;

    [BindProperty(SupportsGet = true)]
    public string EquipmentId { get; set; } = string.Empty;

    public Equipment? Equipment { get; private set; }
    public IReadOnlyList<EquipmentRepairHistory> History { get; private set; } = Array.Empty<EquipmentRepairHistory>();

    // Loads equipment information and repair history
    public IActionResult OnGet()
    {
        Equipment = _equipmentService.GetById(EquipmentId, includeHistory: true);
        if (Equipment is null) return NotFound();
        History = Equipment.RepairHistory.OrderBy(entry => entry.CreatedDate).ToList();
        return Page();
    }

    // Updates equipment status to repair
    public IActionResult OnPostSendToRepair(string equipmentId, int quantity, string? remarks)
        => CanUpdateEquipmentStatus()
            ? RepairResponse(_equipmentService.SendToRepair(equipmentId?.Trim() ?? string.Empty, quantity, remarks, OperatorRole(), OperatorUserId()))
            : Forbid();

    // Updates equipment status after repair completion
    public IActionResult OnPostMarkAsRepaired(string equipmentId, int quantity, string? remarks)
        => CanUpdateEquipmentStatus()
            ? RepairResponse(_equipmentService.MarkAsRepaired(equipmentId?.Trim() ?? string.Empty, quantity, remarks, OperatorRole(), OperatorUserId()))
            : Forbid();

    // Marks equipment as damaged
    public IActionResult OnPostMarkAsDamaged(string equipmentId, int quantity, string? remarks)
        => CanUpdateEquipmentStatus()
            ? RepairResponse(_equipmentService.MarkAsDamaged(equipmentId?.Trim() ?? string.Empty, quantity, remarks, OperatorRole(), OperatorUserId()))
            : Forbid();

    // Marks equipment as broken
    public IActionResult OnPostMarkAsBroken(string equipmentId, int quantity, string? remarks)
        => CanUpdateEquipmentStatus()
            ? RepairResponse(_equipmentService.MarkAsBroken(equipmentId?.Trim() ?? string.Empty, quantity, remarks, OperatorRole(), OperatorUserId()))
            : Forbid();

    // Deletes equipment record
    public IActionResult OnPostDelete(string equipmentId)
    {
        if (!CanUpdateEquipmentStatus()) return Forbid();

        var result = _equipmentService.Delete(equipmentId);
        return new JsonResult(new { success = result.Success, message = result.Message });
    }

    // Returns updated equipment data and history after changes
    private JsonResult RepairResponse(EquipmentOperationResult result)
    {
        var equipment = result.Equipment;
        var history = equipment is null
            ? Array.Empty<EquipmentRepairHistory>()
            : _equipmentService.GetRepairHistory(equipment.EquipmentId).ToArray();

        return new JsonResult(new
        {
            success = result.Success,
            message = result.Message,
            errors = result.Success ? null : new Dictionary<string, string[]> { ["Quantity"] = [result.Message] },
            equipment = equipment is null ? null : ToEquipment(equipment),
            history = history.Select(ToHistory)
        });
    }

    // Converts equipment data for frontend response
    private static object ToEquipment(Equipment equipment) => new
    {
        equipmentId = equipment.EquipmentId,
        equipmentName = equipment.EquipmentName,
        description = equipment.Description,
        categoryId = equipment.CategoryId,
        categoryName = equipment.Category.CategoryName,
        condition = equipment.Condition,
        totalQuantity = equipment.TotalQuantity,
        availableQuantity = equipment.AvailableQuantity,
        underRepairQuantity = equipment.UnderRepairQuantity,
        damagedQuantity = equipment.DamagedQuantity,
        brokenQuantity = equipment.BrokenQuantity,
        status = equipment.Status
    };

    // Converts repair history data for frontend response
    private static object ToHistory(EquipmentRepairHistory entry) => new
    {
        actionType = entry.ActionType,
        quantity = entry.Quantity,
        previousStatus = entry.PreviousStatus,
        newStatus = entry.NewStatus,
        remarks = entry.Remarks,
        createdBy = entry.CreatedBy,
        createdDate = entry.CreatedDate
    };

    public bool CanUpdateEquipmentStatus() => AppPermissions.CanManageInventory(User);

    private string OperatorRole() => AppRoles.Label(User.FindFirstValue(ClaimTypes.Role));

    private int? OperatorUserId() =>
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId) ? userId : null;
}
