using RMJHR_Gym_Management_System.Models;

namespace RMJHR_Gym_Management_System.Services;

public sealed record StockInOperationResult(
    bool Success,
    string Message,
    string StockNumber = "",
    IReadOnlyList<InventoryItem>? Items = null);

public sealed record StockInDeliverySummary(
    long Id,
    string StockNumber,
    DateTime DeliveryDate,
    string Supplier,
    int TotalItems,
    int TotalQuantity,
    string Remarks,
    string CreatedBy);

public sealed record StockInDeliveryItemDetails(
    string EquipmentId,
    string EquipmentName,
    string Description,
    int Quantity,
    int BalanceAfter);

public sealed record StockInDeliveryDetails(
    string StockNumber,
    DateTime DeliveryDate,
    string Supplier,
    string ReferenceNumber,
    string Remarks,
    string CreatedBy,
    IReadOnlyList<StockInDeliveryItemDetails> Items);

public interface IStockInService
{
    Task<string> PreviewNextStockNumberAsync();
    Task<StockInOperationResult> CreateDeliveryAsync(InventoryStockInForm form, string? userName, int? userId = null);
    IReadOnlyList<StockInDeliverySummary> GetDeliveryHistory(int take = 8);
    StockInDeliveryDetails? GetDeliveryDetails(string stockNumber);
}
