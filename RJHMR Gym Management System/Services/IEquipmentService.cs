using RJHMR_Gym_Management_System.Models;

namespace RJHMR_Gym_Management_System.Services;

public sealed record EquipmentDashboard(
    IReadOnlyList<Equipment> Items,
    int TotalEquipment,
    int TotalQuantity,
    int AvailableQuantity,
    int UnderRepairQuantity,
    int DamagedQuantity);

public sealed record EquipmentOperationResult(bool Success, string Message, Equipment? Equipment = null);

public interface IEquipmentService
{
    EquipmentDashboard GetDashboard(string? searchTerm = null);
    Equipment? GetById(string id, bool includeHistory = false);
    IReadOnlyList<EquipmentRepairHistory> GetRepairHistory(string equipmentId);
    bool NameExists(string name, string? excludingId = null);
    bool HasInventoryReference(string equipmentId);
    EquipmentOperationResult Add(string name);
    EquipmentOperationResult Update(string id, string name, int totalQuantity);
    EquipmentOperationResult Delete(string id);
    EquipmentOperationResult SetTotalFromInventory(string id, int totalQuantity);
    EquipmentOperationResult SendToRepair(string id, int quantity, string? remarks = null, string? createdBy = null);
    EquipmentOperationResult MarkAsRepaired(string id, int quantity, string? remarks = null, string? createdBy = null);
    EquipmentOperationResult MarkAsDamaged(string id, int quantity, string? remarks = null, string? createdBy = null);
}
