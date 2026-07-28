using Microsoft.EntityFrameworkCore;
using RJHMR_Gym_Management_System.Data;

namespace RJHMR_Gym_Management_System.Services;

public sealed class StockReportService : IStockReportService
{
    private const string StockIn = "Stock In";
    private const string StockOut = "Stock Out";
    private const string InitialStock = "Initial Stock";
    private readonly ApplicationDbContext _db;

    public StockReportService(ApplicationDbContext db) => _db = db;

    public async Task<StockReportResult> GetDeliveriesAsync(StockReportFilter filter)
    {
        var pageSize = filter.PageSize <= 0 ? 10 : filter.PageSize;
        var pageIndex = filter.PageIndex <= 0 ? 1 : filter.PageIndex;
        var normalizedType = Normalize(filter.TransactionType);

        var stockInDeliveries = await GetStockInSummariesAsync(filter);
        var movementDeliveries = await GetTransactionSummariesAsync(filter);

        var combined = stockInDeliveries
            .Concat(movementDeliveries)
            .Where(item => string.IsNullOrWhiteSpace(normalizedType) ||
                item.TransactionType.Equals(normalizedType, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(item => item.DeliveryDate)
            .ThenByDescending(item => item.DeliveryReference)
            .ToList();

        var totalRecords = combined.Count;
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalRecords / (double)pageSize));
        pageIndex = Math.Clamp(pageIndex, 1, totalPages);

        return new StockReportResult(
            combined.Skip((pageIndex - 1) * pageSize).Take(pageSize).ToList(),
            totalRecords,
            pageIndex,
            pageSize);
    }

    public async Task<StockReportDeliveryDetails?> GetDeliveryDetailsAsync(string deliveryReference, string transactionType)
    {
        var reference = Normalize(deliveryReference);
        var type = Normalize(transactionType);
        if (string.IsNullOrWhiteSpace(reference)) return null;

        return type.Equals(StockIn, StringComparison.OrdinalIgnoreCase)
            ? await GetStockInDetailsAsync(reference)
            : await GetTransactionDetailsAsync(reference, type);
    }

    private async Task<List<StockReportDeliverySummary>> GetStockInSummariesAsync(StockReportFilter filter)
    {
        var query = _db.StockInHeaders.AsNoTracking();
        query = ApplyHeaderFilters(query, filter);

        var headers = await query
            .Include(header => header.Items)
                .ThenInclude(item => item.Equipment)
            .OrderByDescending(header => header.DeliveryDate)
            .ThenByDescending(header => header.Id)
            .ToListAsync();

        return headers
            .Select(header => new StockReportDeliverySummary(
                header.StockNumber,
                header.StockNumber,
                header.DeliveryDate,
                StockIn,
                string.Join(", ", header.Items
                    .OrderBy(item => item.EquipmentNameSnapshot)
                    .Select(item => FormatItemPreview(
                        item.EquipmentNameSnapshot,
                        item.Equipment == null ? string.Empty : item.Equipment.Description ?? string.Empty,
                        item.Quantity))),
                header.Items.Count,
                header.Items.Sum(item => item.Quantity),
                header.Supplier,
                header.ReferenceNumber,
                header.Remarks,
                header.CreatedBy,
                header.Status))
            .ToList();
    }

    private async Task<List<StockReportDeliverySummary>> GetTransactionSummariesAsync(StockReportFilter filter)
    {
        var query = _db.InventoryTransactions.AsNoTracking()
            .Include(item => item.InventoryItem)
                .ThenInclude(item => item!.Equipment)
            .Where(item => item.Type != StockIn && item.Type != InitialStock);

        if (filter.DeliveryDate.HasValue)
        {
            var start = filter.DeliveryDate.Value.Date;
            var end = start.AddDays(1);
            query = query.Where(item => item.TransactionDate >= start && item.TransactionDate < end);
        }

        var search = Normalize(filter.SearchTerm);
        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(item =>
                item.ReferenceNumber.Contains(search) ||
                item.ItemName.Contains(search) ||
                (item.InventoryItem != null && item.InventoryItem.Equipment != null && (item.InventoryItem.Equipment.Description ?? string.Empty).Contains(search)) ||
                item.InventoryItemId.Contains(search));
        }

        var type = Normalize(filter.TransactionType);
        if (!string.IsNullOrWhiteSpace(type))
            query = query.Where(item => item.Type == type);

        var rows = await query
            .OrderByDescending(item => item.TransactionDate)
            .ThenByDescending(item => item.Id)
            .Select(item => new
            {
                item.Id,
                item.Type,
                item.TransactionDate,
                item.ReferenceNumber,
                item.ItemName,
                Description = item.InventoryItem == null || item.InventoryItem.Equipment == null ? string.Empty : item.InventoryItem.Equipment.Description,
                item.Quantity,
                item.UserName,
                item.Remarks
            })
            .ToListAsync();

        return rows
            .GroupBy(item => string.IsNullOrWhiteSpace(item.ReferenceNumber) ? $"TXN-{item.Id}" : item.ReferenceNumber)
            .Select(group =>
            {
                var first = group.OrderByDescending(item => item.TransactionDate).ThenByDescending(item => item.Id).First();
                var reference = string.IsNullOrWhiteSpace(first.ReferenceNumber) ? $"TXN-{first.Id}" : first.ReferenceNumber;
                return new StockReportDeliverySummary(
                    reference,
                    reference,
                    first.TransactionDate,
                    first.Type,
                    string.Join(", ", group.OrderBy(item => item.ItemName).Select(item => FormatItemPreview(item.ItemName, item.Description ?? string.Empty, item.Quantity))),
                    group.Count(),
                    group.Sum(item => item.Quantity),
                    string.Empty,
                    first.ReferenceNumber,
                    first.Remarks,
                    first.UserName,
                    "Completed");
            })
            .ToList();
    }

    private async Task<StockReportDeliveryDetails?> GetStockInDetailsAsync(string stockNumber)
    {
        return await _db.StockInHeaders
            .AsNoTracking()
            .Where(header => header.StockNumber == stockNumber)
            .Select(header => new StockReportDeliveryDetails(
                header.StockNumber,
                header.StockNumber,
                header.DeliveryDate,
                StockIn,
                header.Supplier,
                header.ReferenceNumber,
                header.Remarks,
                header.CreatedBy,
                header.Status,
                header.Items
                    .OrderBy(item => item.EquipmentNameSnapshot)
                    .Select(item => new StockReportItemDetails(
                        item.EquipmentId,
                        item.EquipmentNameSnapshot,
                        item.Equipment == null ? string.Empty : item.Equipment.Description ?? string.Empty,
                        item.Quantity,
                        item.BalanceAfter - item.Quantity,
                        item.BalanceAfter))
                    .ToList()))
            .FirstOrDefaultAsync();
    }

    private async Task<StockReportDeliveryDetails?> GetTransactionDetailsAsync(string deliveryReference, string transactionType)
    {
        var query = _db.InventoryTransactions.AsNoTracking()
            .Include(item => item.InventoryItem)
                .ThenInclude(item => item!.Equipment)
            .Where(item => item.Type != StockIn && item.Type != InitialStock);

        if (deliveryReference.StartsWith("TXN-", StringComparison.OrdinalIgnoreCase) &&
            long.TryParse(deliveryReference[4..], out var transactionId))
        {
            query = query.Where(item => item.Id == transactionId);
        }
        else
        {
            query = query.Where(item => item.ReferenceNumber == deliveryReference);
        }

        if (!string.IsNullOrWhiteSpace(transactionType))
            query = query.Where(item => item.Type == transactionType);

        var transactions = await query
            .OrderBy(item => item.ItemName)
            .Select(item => new
            {
                item.Id,
                item.InventoryItemId,
                EquipmentId = item.InventoryItem == null ? string.Empty : item.InventoryItem.EquipmentId,
                item.ItemName,
                Description = item.InventoryItem == null || item.InventoryItem.Equipment == null ? string.Empty : item.InventoryItem.Equipment.Description,
                item.Type,
                item.Quantity,
                item.TransactionDate,
                item.UserName,
                item.ReferenceNumber,
                item.Remarks,
                item.BalanceAfter
            })
            .ToListAsync();

        if (transactions.Count == 0) return null;

        var first = transactions.OrderByDescending(item => item.TransactionDate).ThenByDescending(item => item.Id).First();
        var reference = string.IsNullOrWhiteSpace(first.ReferenceNumber) ? $"TXN-{first.Id}" : first.ReferenceNumber;
        return new StockReportDeliveryDetails(
            reference,
            reference,
            first.TransactionDate,
            first.Type,
            string.Empty,
            first.ReferenceNumber,
            first.Remarks,
            first.UserName,
            "Completed",
            transactions.Select(item => new StockReportItemDetails(
                item.EquipmentId,
                item.ItemName,
                item.Description ?? string.Empty,
                item.Quantity,
                CalculatePreviousQuantity(item.Type, item.Quantity, item.BalanceAfter),
                item.BalanceAfter))
                .ToList());
    }

    private static IQueryable<Models.StockInHeader> ApplyHeaderFilters(IQueryable<Models.StockInHeader> query, StockReportFilter filter)
    {
        if (filter.DeliveryDate.HasValue)
        {
            var start = filter.DeliveryDate.Value.Date;
            var end = start.AddDays(1);
            query = query.Where(item => item.DeliveryDate >= start && item.DeliveryDate < end);
        }

        var search = Normalize(filter.SearchTerm);
        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(item =>
                item.StockNumber.Contains(search) ||
                item.ReferenceNumber.Contains(search) ||
                item.Supplier.Contains(search));
        }

        return query;
    }

    private static int CalculatePreviousQuantity(string type, int quantity, int balanceAfter)
    {
        if (type.Equals(StockOut, StringComparison.OrdinalIgnoreCase) ||
            type.Equals("Adjustment Decrease", StringComparison.OrdinalIgnoreCase))
            return balanceAfter + quantity;

        if (type.Equals("Adjustment Increase", StringComparison.OrdinalIgnoreCase))
            return Math.Max(0, balanceAfter - quantity);

        return balanceAfter;
    }

    private static string FormatItemPreview(string equipmentName, string description, int quantity)
    {
        var displayName = string.IsNullOrWhiteSpace(description)
            ? equipmentName
            : $"{equipmentName} - {description}";
        return $"{displayName} ({quantity})";
    }

    private static string Normalize(string? value) => value?.Trim() ?? string.Empty;
}
