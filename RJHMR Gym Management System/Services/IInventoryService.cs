using RJHMR_Gym_Management_System.Models;

namespace RJHMR_Gym_Management_System.Services;

public sealed record InventoryOperationResult(bool Success, string Message, InventoryItem? Item = null);

public interface IInventoryService
{
    IReadOnlyList<InventoryItem> GetActiveItems();
    IReadOnlyList<InventoryTransaction> GetTransactions();
    IReadOnlyList<Equipment> GetEquipmentOptions();
    InventoryItem? GetById(string id);
    bool HasActiveRecordForEquipment(string equipmentId);
    InventoryOperationResult Add(InventoryItemForm form, string? userName);
    InventoryOperationResult Update(InventoryEditForm form, string? userName);
    InventoryOperationResult Archive(string id, string? userName);
    InventoryOperationResult StockIn(InventoryStockInForm form, string? userName);
    InventoryOperationResult StockOut(InventoryStockOutForm form, string? userName);
    InventoryOperationResult Adjust(InventoryAdjustmentForm form, string? userName);
}
