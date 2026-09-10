using RMJHR_Gym_Management_System.Models;

namespace RMJHR_Gym_Management_System.Services;

public sealed record EquipmentManagementData(
    IReadOnlyList<Equipment> Items,
    int TotalEquipment,
    int TotalQuantity,
    int AvailableQuantity,
    int UnderRepairQuantity,
    int DamagedQuantity,
    int BrokenQuantity);

public sealed record EquipmentOperationResult(bool Success, string Message, Equipment? Equipment = null);
public sealed record EquipmentCategoryOperationResult(bool Success, string Message, EquipmentCategory? Category = null);
public sealed record EquipmentCategorySummary(int CategoryId, string CategoryName, int EquipmentCount);

public interface IEquipmentService
{
    EquipmentManagementData GetEquipmentManagementData(string? searchTerm = null);
    IReadOnlyList<EquipmentCategory> GetActiveCategories();
    IReadOnlyList<EquipmentCategorySummary> GetCategories();
    EquipmentCategoryOperationResult AddCategory(string name);
    EquipmentCategoryOperationResult UpdateCategory(int id, string name);
    EquipmentCategoryOperationResult DeleteCategory(int id);
    Equipment? GetById(string id, bool includeHistory = false);
    IReadOnlyList<EquipmentRepairHistory> GetRepairHistory(string equipmentId);
    bool EquipmentExists(string name, string? description, int categoryId, string? excludingId = null);
    bool NameExists(string name, string? excludingId = null);
    EquipmentOperationResult Add(string name, string? description, int categoryId, string? createdBy = null, int? createdByUserId = null);
    EquipmentOperationResult Update(string id, string name, string? description, int categoryId, int totalQuantity);
    EquipmentOperationResult Delete(string id);
    EquipmentOperationResult SetTotalFromInventory(string id, int totalQuantity);
    EquipmentOperationResult SendToRepair(string id, int quantity, string? remarks = null, string? createdBy = null, int? createdByUserId = null);
    EquipmentOperationResult MarkAsRepaired(string id, int quantity, string? remarks = null, string? createdBy = null, int? createdByUserId = null);
    EquipmentOperationResult MarkAsDamaged(string id, int quantity, string? remarks = null, string? createdBy = null, int? createdByUserId = null);
    EquipmentOperationResult MarkAsBroken(string id, int quantity, string? remarks = null, string? createdBy = null, int? createdByUserId = null);
}
