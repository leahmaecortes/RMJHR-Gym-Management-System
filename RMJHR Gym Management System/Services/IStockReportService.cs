namespace RMJHR_Gym_Management_System.Services;

public sealed class StockReportFilter
{
    public DateTime? DeliveryDate { get; set; }
    public DateTime? DateFrom { get; set; }
    public DateTime? DateTo { get; set; }
    public string SearchTerm { get; set; } = string.Empty;
    public string TransactionType { get; set; } = string.Empty;
    public int PageIndex { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}

public sealed class InventoryReportFilter
{
    public DateTime? ReportDate { get; set; }
    public DateTime? DateFrom { get; set; }
    public DateTime? DateTo { get; set; }
    public string InventoryItemId { get; set; } = string.Empty;
    public string TransactionType { get; set; } = string.Empty;
    public string StockStatus { get; set; } = string.Empty;
    public string SearchTerm { get; set; } = string.Empty;
}

public sealed record StockReportResult(
    IReadOnlyList<StockReportDeliverySummary> Deliveries,
    int TotalRecords,
    int PageIndex,
    int PageSize)
{
    public int TotalPages => Math.Max(1, (int)Math.Ceiling(TotalRecords / (double)PageSize));
}

public sealed record StockReportDeliverySummary(
    string DeliveryReference,
    string StockNumber,
    DateTime DeliveryDate,
    string TransactionType,
    string ItemsPreview,
    int TotalItems,
    int TotalQuantity,
    string Supplier,
    string ReferenceNumber,
    string Remarks,
    string CreatedBy,
    string Status);

public sealed record StockReportDeliveryDetails(
    string DeliveryReference,
    string StockNumber,
    DateTime DeliveryDate,
    string TransactionType,
    string Supplier,
    string ReferenceNumber,
    string Remarks,
    string CreatedBy,
    string Status,
    IReadOnlyList<StockReportItemDetails> Items);

public sealed record StockReportItemDetails(
    string EquipmentId,
    string InventoryItemId,
    string EquipmentName,
    string Description,
    int Quantity,
    int PreviousQuantity,
    int NewQuantity);

public sealed class StockReportEditItemRequest
{
    public string InventoryItemId { get; set; } = string.Empty;
    public int Quantity { get; set; }
}

public sealed class StockReportEditRequest
{
    public string DeliveryReference { get; set; } = string.Empty;
    public string TransactionType { get; set; } = string.Empty;
    public DateTime DeliveryDate { get; set; }
    public string? Supplier { get; set; }
    public List<StockReportEditItemRequest> Items { get; set; } = new();
}

public sealed record StockReportMutationResult(bool Success, string Message);

public sealed record StockReportInventoryOption(
    string InventoryItemId,
    string EquipmentId,
    string EquipmentName,
    string Description,
    int Quantity,
    int AvailableQuantity);

public sealed record InventoryReportSummary(
    int TotalInventoryItems,
    long TotalTrackedQuantity,
    long TotalStockIn,
    long TotalStockOut,
    long TotalAdjustments,
    int LowStockItems);

public sealed record InventoryReportItemRow(
    string InventoryId,
    string EquipmentId,
    string EquipmentName,
    string Description,
    int CurrentQuantity,
    string StockStatus,
    DateTime? LastStockInDate,
    DateTime? LastStockOutDate,
    DateTime? LastAdjustmentDate,
    int TotalStockIn,
    int TotalStockOut,
    int TotalAdjustments,
    string LastSupplier);

public sealed record InventoryReportMovementRow(
    DateTime TransactionDate,
    string InventoryId,
    string EquipmentName,
    string Description,
    string TransactionType,
    int Quantity,
    int PreviousQuantity,
    int NewQuantity,
    string Supplier,
    string PerformedBy,
    string Notes);

public sealed record InventoryDailyReportRow(
    DateTime ReportDate,
    string InventoryId,
    string EquipmentId,
    string EquipmentName,
    string Description,
    long PreviousQuantity,
    long StockIn,
    long StockOut,
    long Adjustment,
    long EndingQuantity);

public sealed record InventoryReportResult(
    InventoryReportSummary Summary,
    IReadOnlyList<InventoryReportItemRow> Items,
    IReadOnlyList<InventoryReportMovementRow> Movements,
    IReadOnlyList<StockReportInventoryOption> InventoryOptions,
    DateTime ReportDate,
    string ValidationMessage,
    IReadOnlyList<InventoryDailyReportRow> DailyRows);

public interface IStockReportService
{
    Task<StockReportResult> GetDeliveriesAsync(StockReportFilter filter);
    Task<StockReportDeliveryDetails?> GetDeliveryDetailsAsync(string deliveryReference, string transactionType, DateTime? deliveryDate = null);
    Task<IReadOnlyList<StockReportInventoryOption>> GetInventoryOptionsAsync();
    Task<InventoryReportResult> GetInventoryReportAsync(InventoryReportFilter filter);
    Task<StockReportMutationResult> UpdateDeliveryAsync(StockReportEditRequest request, string? userName, int? userId = null, string? authorisedBy = null);
    Task<StockReportMutationResult> DeleteDeliveryAsync(string deliveryReference, string transactionType, string? userName, int? userId = null);
}
