namespace RJHMR_Gym_Management_System.Services;

public sealed class StockReportFilter
{
    public DateTime? DeliveryDate { get; set; }
    public string SearchTerm { get; set; } = string.Empty;
    public string TransactionType { get; set; } = string.Empty;
    public int PageIndex { get; set; } = 1;
    public int PageSize { get; set; } = 10;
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
    string EquipmentName,
    int Quantity,
    int PreviousQuantity,
    int NewQuantity,
    string Description);

public interface IStockReportService
{
    Task<StockReportResult> GetDeliveriesAsync(StockReportFilter filter);
    Task<StockReportDeliveryDetails?> GetDeliveryDetailsAsync(string deliveryReference, string transactionType);
}
