using RMJHR_Gym_Management_System.Models;

namespace RMJHR_Gym_Management_System.Services;

public sealed record InventoryOperationResult(bool Success, string Message, InventoryItem? Item = null);

public interface IInventoryService
{
    IReadOnlyList<InventoryItem> GetActiveItems();
    IReadOnlyList<InventoryTransaction> GetTransactions();
    IReadOnlyList<Equipment> GetEquipmentOptions();
    IReadOnlyList<AdjustmentStockNumberOption> GetAdjustmentStockNumbers();
    InventoryItem? GetById(string id);
    bool HasActiveRecordForEquipment(string equipmentId);
    InventoryOperationResult Add(InventoryItemForm form, string? userName);
    InventoryOperationResult Update(InventoryEditForm form, string? userName);
    InventoryOperationResult Delete(string id);
    InventoryOperationResult StockOut(InventoryStockOutForm form, string? userName);
    InventoryOperationResult Adjust(InventoryAdjustmentForm form, AdjustmentAuthorizationContext authorization);
    AdministratorPinResult AuthorizeAdjustment(AdjustmentAuthorizationContext authorization);
}
