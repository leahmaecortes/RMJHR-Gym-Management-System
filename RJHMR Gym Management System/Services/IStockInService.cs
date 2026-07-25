using RJHMR_Gym_Management_System.Models;

namespace RJHMR_Gym_Management_System.Services;

public sealed record StockInOperationResult(
    bool Success,
    string Message,
    string StockNumber = "",
    IReadOnlyList<InventoryItem>? Items = null);

public interface IStockInService
{
    StockInOperationResult CreateDelivery(InventoryStockInForm form, string? userName);
}
