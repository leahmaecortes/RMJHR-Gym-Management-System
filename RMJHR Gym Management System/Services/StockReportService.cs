using Microsoft.EntityFrameworkCore;
using RMJHR_Gym_Management_System.Data;
using System.Text.RegularExpressions;

namespace RMJHR_Gym_Management_System.Services;

public sealed class StockReportService : IStockReportService
{
    private const string StockIn = "Stock In";
    private const string StockOut = "Stock Out";
    private const string InitialStock = "Initial Stock";
    private const string EditStockIn = "Edit Stock In";
    private const string EditStockOut = "Edit Stock Out";
    private const string VoidStockIn = "Void Stock In";
    private const string VoidStockOut = "Void Stock Out";
    private const string StockInItemSource = "StockInItem";
    private const string InventoryTransactionSource = "InventoryTransaction";
    private readonly ApplicationDbContext _db;
    private readonly IAppDateTimeProvider _clock;

    public StockReportService(ApplicationDbContext db, IAppDateTimeProvider clock)
    {
        _db = db;
        _clock = clock;
    }

    public async Task<StockReportResult> GetDeliveriesAsync(StockReportFilter filter)
    {
        var pageSize = filter.PageSize <= 0 ? 10 : filter.PageSize;
        var pageIndex = filter.PageIndex <= 0 ? 1 : filter.PageIndex;
        var normalizedType = Normalize(filter.TransactionType);

        var auditUsers = await _db.Users.AsNoTracking().ToListAsync();
        var stockInDeliveries = await GetStockInSummariesAsync(filter, auditUsers);
        var movementDeliveries = await GetTransactionSummariesAsync(filter, auditUsers);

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

    public async Task<StockReportDeliveryDetails?> GetDeliveryDetailsAsync(string deliveryReference, string transactionType, DateTime? deliveryDate = null)
    {
        var reference = Normalize(deliveryReference);
        var type = Normalize(transactionType);
        if (string.IsNullOrWhiteSpace(reference)) return null;

        return type.Equals(StockIn, StringComparison.OrdinalIgnoreCase)
            ? await GetStockInDetailsAsync(reference, deliveryDate)
            : await GetTransactionDetailsAsync(reference, type, deliveryDate);
    }

    private async Task<List<StockReportDeliverySummary>> GetStockInSummariesAsync(StockReportFilter filter, IReadOnlyList<Models.User> auditUsers)
    {
        var selectedDateRange = GetStockReportDateRange(filter);
        var query = _db.StockInHeaders.AsNoTracking();
        query = selectedDateRange.HasValue
            ? query.Where(header => header.Status != Models.StockInStatuses.Voided || header.VoidedAt == null || header.VoidedAt > selectedDateRange.Value.ExclusiveEnd)
            : query.Where(header => header.Status != Models.StockInStatuses.Voided);
        query = ApplyHeaderFilters(query, filter);

        var headers = await query
            .Include(header => header.CreatedByUser)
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
                header.Supplier ?? string.Empty,
                header.ReferenceNumber,
                header.Remarks,
                StaffDisplayName.ForStockReportRole(header.CreatedByUser, header.CreatedBy, auditUsers),
                header.Status))
            .ToList();
    }

    private async Task<List<StockReportDeliverySummary>> GetTransactionSummariesAsync(StockReportFilter filter, IReadOnlyList<Models.User> auditUsers)
    {
        var selectedDateRange = GetStockReportDateRange(filter);
        var query = _db.InventoryTransactions.AsNoTracking()
            .Include(item => item.InventoryItem)
                .ThenInclude(item => item!.Equipment)
            .Where(item => item.Type != StockIn && item.Type != InitialStock &&
                item.Type != EditStockIn && item.Type != EditStockOut);

        query = selectedDateRange.HasValue
            ? query.Where(item => !item.IsVoided || item.VoidedAt == null || item.VoidedAt > selectedDateRange.Value.ExclusiveEnd)
            : query.Where(item => !item.IsVoided);

        if (selectedDateRange.HasValue)
        {
            var range = selectedDateRange.Value;
            query = query.Where(item => item.TransactionDate >= range.Start && item.TransactionDate < range.ExclusiveEnd);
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
        {
            query = type.Equals("Adjust Stock", StringComparison.OrdinalIgnoreCase)
                ? query.Where(item => item.Type == "Adjustment Increase" ||
                    item.Type == "Adjustment Decrease" ||
                    item.Type == "Exact Quantity Adjustment" ||
                    item.Type == "Adjust Stock")
                : query.Where(item => item.Type == type);
        }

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
                CreatedByUserRole = item.CreatedByUser == null ? null : item.CreatedByUser.Role,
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
                    DisplayTransactionType(first.Type),
                    string.Join(", ", group.OrderBy(item => item.ItemName).Select(item => FormatItemPreview(item.ItemName, item.Description ?? string.Empty, item.Quantity))),
                    group.Count(),
                    group.Sum(item => item.Quantity),
                    string.Empty,
                    first.ReferenceNumber,
                    first.Remarks,
                    StaffDisplayName.ForStockReportRole(null, first.UserName, auditUsers),
                    "Completed");
            })
            .ToList();
    }

    private async Task<StockReportDeliveryDetails?> GetStockInDetailsAsync(string stockNumber, DateTime? deliveryDate)
    {
        var query = _db.StockInHeaders
            .AsNoTracking()
            .Where(header => header.StockNumber == stockNumber);

        var selectedDateRange = GetSelectedDateRange(deliveryDate);
        if (selectedDateRange.HasValue)
        {
            var range = selectedDateRange.Value;
            query = query.Where(header => header.DeliveryDate >= range.Start && header.DeliveryDate < range.ExclusiveEnd &&
                (header.Status != Models.StockInStatuses.Voided || header.VoidedAt == null || header.VoidedAt > range.ExclusiveEnd));
        }
        else
        {
            query = query.Where(header => header.Status != Models.StockInStatuses.Voided);
        }

        var header = await query
            .Select(header => new
            {
                header.StockNumber,
                header.DeliveryDate,
                header.Supplier,
                header.ReferenceNumber,
                header.Remarks,
                header.CreatedBy,
                CreatedByUserRole = header.CreatedByUser == null ? null : header.CreatedByUser.Role,
                header.Status,
                header.CreatedDate,
                Items = header.Items
                    .OrderBy(item => item.EquipmentNameSnapshot)
                    .Select(item => new
                    {
                        item.Id,
                        item.EquipmentId,
                        item.InventoryItemId,
                        item.EquipmentNameSnapshot,
                        Description = item.Equipment == null ? string.Empty : item.Equipment.Description ?? string.Empty,
                        item.Quantity,
                        item.BalanceAfter
                    })
                    .ToList()
            })
            .FirstOrDefaultAsync();

        if (header is null) return null;

        var targetEvents = header.Items
            .Select(item => new HistoricalLedgerEvent(
                StockInItemSource,
                item.Id,
                item.InventoryItemId,
                StockIn,
                item.Quantity,
                item.BalanceAfter,
                string.Empty,
                header.DeliveryDate,
                header.CreatedDate,
                item.Id))
            .ToList();
        var balances = await CalculateHistoricalBalancesAsync(targetEvents);

        return new StockReportDeliveryDetails(
            header.StockNumber,
            header.StockNumber,
            header.DeliveryDate,
            StockIn,
            header.Supplier ?? string.Empty,
            header.ReferenceNumber,
            header.Remarks,
            DisplayName(header.CreatedByUserRole, header.CreatedBy),
            header.Status,
            header.Items.Select(item =>
            {
                var balance = balances.GetValueOrDefault(
                    (StockInItemSource, item.Id),
                    BuildFallbackBalance(StockIn, item.Quantity, item.BalanceAfter, string.Empty));
                return new StockReportItemDetails(
                    item.EquipmentId,
                    item.InventoryItemId,
                    item.EquipmentNameSnapshot,
                    item.Description ?? string.Empty,
                    item.Quantity,
                    balance.PreviousQuantity,
                    balance.NewQuantity);
            }).ToList());
    }

    private async Task<StockReportDeliveryDetails?> GetTransactionDetailsAsync(string deliveryReference, string transactionType, DateTime? deliveryDate)
    {
        var query = _db.InventoryTransactions.AsNoTracking()
            .Include(item => item.InventoryItem)
                .ThenInclude(item => item!.Equipment)
            .Where(item => item.Type != StockIn && item.Type != InitialStock &&
                item.Type != EditStockIn && item.Type != EditStockOut);

        var selectedDateRange = GetSelectedDateRange(deliveryDate);
        if (selectedDateRange.HasValue)
        {
            var range = selectedDateRange.Value;
            query = query.Where(item => item.TransactionDate >= range.Start && item.TransactionDate < range.ExclusiveEnd &&
                (!item.IsVoided || item.VoidedAt == null || item.VoidedAt > range.ExclusiveEnd));
        }
        else
        {
            query = query.Where(item => !item.IsVoided);
        }

        if (deliveryReference.StartsWith("TXN-", StringComparison.OrdinalIgnoreCase) &&
            long.TryParse(deliveryReference[4..], out var transactionId))
        {
            query = query.Where(item => item.Id == transactionId);
        }
        else
        {
            query = query.Where(item => item.ReferenceNumber == deliveryReference);
        }

        query = ApplyTransactionTypeFilter(query, transactionType);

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
                CreatedByUserRole = item.CreatedByUser == null ? null : item.CreatedByUser.Role,
                item.ReferenceNumber,
                item.Remarks,
                item.BalanceAfter
            })
            .ToListAsync();

        if (transactions.Count == 0) return null;

        var targetEvents = transactions
            .Select(item => new HistoricalLedgerEvent(
                InventoryTransactionSource,
                item.Id,
                item.InventoryItemId,
                item.Type,
                item.Quantity,
                item.BalanceAfter,
                item.Remarks,
                item.TransactionDate,
                item.TransactionDate,
                item.Id))
            .ToList();
        var balances = await CalculateHistoricalBalancesAsync(targetEvents);
        var first = transactions.OrderByDescending(item => item.TransactionDate).ThenByDescending(item => item.Id).First();
        var reference = string.IsNullOrWhiteSpace(first.ReferenceNumber) ? $"TXN-{first.Id}" : first.ReferenceNumber;
        return new StockReportDeliveryDetails(
            reference,
            reference,
            first.TransactionDate,
            DisplayTransactionType(first.Type),
            string.Empty,
            first.ReferenceNumber,
            first.Remarks,
                    DisplayName(first.CreatedByUserRole, first.UserName),
            "Completed",
            transactions.Select(item =>
            {
                var balance = balances.GetValueOrDefault(
                    (InventoryTransactionSource, item.Id),
                    BuildFallbackBalance(item.Type, item.Quantity, item.BalanceAfter, item.Remarks));
                return new StockReportItemDetails(
                    item.EquipmentId,
                    item.InventoryItemId,
                    item.ItemName,
                    item.Description ?? string.Empty,
                    item.Quantity,
                    balance.PreviousQuantity,
                    balance.NewQuantity);
            })
                .ToList());
    }

    public async Task<IReadOnlyList<StockReportInventoryOption>> GetInventoryOptionsAsync() => await _db.InventoryItems
        .AsNoTracking()
        .Include(item => item.Equipment)
        .Where(item => !item.IsDeleted)
        .OrderBy(item => item.Equipment!.EquipmentName)
        .Select(item => new StockReportInventoryOption(
            item.Id,
            item.EquipmentId,
            item.Equipment == null ? item.ItemName : item.Equipment.EquipmentName,
            item.Equipment == null ? string.Empty : item.Equipment.Description ?? string.Empty,
            item.Quantity,
            item.Equipment == null ? item.Quantity : item.Equipment.AvailableQuantity))
        .ToListAsync();

    public async Task<InventoryReportResult> GetInventoryReportAsync(InventoryReportFilter filter)
    {
        var rangeStart = (filter.ReportDate ?? filter.DateFrom ?? _clock.Today).Date;
        var reportDate = (filter.ReportDate ?? filter.DateTo ?? filter.DateFrom ?? _clock.Today).Date;
        if (rangeStart > reportDate)
        {
            return new InventoryReportResult(
                new InventoryReportSummary(0, 0, 0, 0, 0, 0),
                Array.Empty<InventoryReportItemRow>(),
                Array.Empty<InventoryReportMovementRow>(),
                Array.Empty<StockReportInventoryOption>(),
                reportDate,
                "Date From cannot be later than Date To.",
                Array.Empty<InventoryDailyReportRow>());
        }

        if (filter.ReportDate.HasValue && reportDate > _clock.Today)
        {
            return new InventoryReportResult(
                new InventoryReportSummary(0, 0, 0, 0, 0, 0),
                Array.Empty<InventoryReportItemRow>(),
                Array.Empty<InventoryReportMovementRow>(),
                Array.Empty<StockReportInventoryOption>(),
                reportDate,
                "No inventory report is available for a future date.",
                Array.Empty<InventoryDailyReportRow>());
        }

        var reportStart = rangeStart.Date;
        var reportEnd = reportDate.Date.AddDays(1);
        var currentItems = await _db.InventoryItems
            .AsNoTracking()
            .Include(item => item.Equipment)
            .Where(item => item.CreatedAt < reportEnd &&
                (!item.IsDeleted || item.DeletedAt == null || item.DeletedAt >= reportStart))
            .OrderBy(item => item.Equipment!.EquipmentName)
            .ToListAsync();

        currentItems = ApplyInventoryFilters(currentItems, filter);
        var itemIds = currentItems.Select(item => item.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var dailyRows = new List<InventoryDailyReportRow>();
        if (itemIds.Count > 0)
        {
            dailyRows.AddRange(await GetInventoryRangeRowsAsync(rangeStart, reportDate, itemIds));
        }

        var itemMetadata = currentItems.ToDictionary(item => item.Id, StringComparer.OrdinalIgnoreCase);
        dailyRows = dailyRows
            .Select(row =>
            {
                if (!itemMetadata.TryGetValue(row.InventoryId, out var item)) return row;
                return row with
                {
                    EquipmentId = string.IsNullOrWhiteSpace(row.EquipmentId) ? item.EquipmentId : row.EquipmentId,
                    EquipmentName = string.IsNullOrWhiteSpace(row.EquipmentName) ? item.Equipment?.EquipmentName ?? item.ItemName : row.EquipmentName,
                    Description = string.IsNullOrWhiteSpace(row.Description) ? item.Equipment?.Description ?? string.Empty : row.Description
                };
            })
            .ToList();

        var dailyByItem = dailyRows
            .GroupBy(row => row.InventoryId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.ToList(), StringComparer.OrdinalIgnoreCase);

        var rows = currentItems
            .Select(item =>
            {
                dailyByItem.TryGetValue(item.Id, out var itemDailyRows);
                itemDailyRows ??= new List<InventoryDailyReportRow>();
                var endingQuantity = itemDailyRows.LastOrDefault()?.EndingQuantity ?? 0;
                var totalStockIn = itemDailyRows.Sum(row => row.StockIn);
                var totalStockOut = itemDailyRows.Sum(row => row.StockOut);
                var totalAdjustments = itemDailyRows.Sum(row => row.Adjustment);

                return new InventoryReportItemRow(
                    item.Id,
                    item.EquipmentId,
                    item.Equipment?.EquipmentName ?? item.ItemName,
                    item.Equipment?.Description ?? string.Empty,
                    (int)Math.Min(int.MaxValue, Math.Max(0, endingQuantity)),
                    Models.InventoryStockStatus.Calculate((int)Math.Min(int.MaxValue, Math.Max(0, endingQuantity)), item.MinimumStockLevel),
                    itemDailyRows.Where(row => row.StockIn > 0).Select(row => (DateTime?)row.ReportDate).Max(),
                    itemDailyRows.Where(row => row.StockOut > 0).Select(row => (DateTime?)row.ReportDate).Max(),
                    itemDailyRows.Where(row => row.Adjustment != 0).Select(row => (DateTime?)row.ReportDate).Max(),
                    (int)Math.Min(int.MaxValue, totalStockIn),
                    (int)Math.Min(int.MaxValue, totalStockOut),
                    (int)Math.Max(int.MinValue, Math.Min(int.MaxValue, totalAdjustments)),
                    string.Empty);
            })
            .ToList();

        var summary = new InventoryReportSummary(
            rows.Count,
            rows.Sum(row => row.CurrentQuantity),
            dailyRows.Sum(row => row.StockIn),
            dailyRows.Sum(row => row.StockOut),
            dailyRows.Sum(row => row.Adjustment),
            rows.Count(row => row.StockStatus == Models.InventoryStockStatus.LowStock));

        var options = currentItems
            .Select(item => new StockReportInventoryOption(
                item.Id,
                item.EquipmentId,
                item.Equipment?.EquipmentName ?? item.ItemName,
                item.Equipment?.Description ?? string.Empty,
                item.Quantity,
                item.Equipment?.AvailableQuantity ?? item.Quantity))
            .ToList();

        var movements = dailyRows
            .Select(row => new InventoryReportMovementRow(
                row.ReportDate,
                row.InventoryId,
                row.EquipmentName,
                row.Description,
                "Daily Summary",
                (int)Math.Min(int.MaxValue, Math.Max(0, row.EndingQuantity)),
                (int)Math.Min(int.MaxValue, Math.Max(0, row.PreviousQuantity)),
                (int)Math.Min(int.MaxValue, Math.Max(0, row.EndingQuantity)),
                string.Empty,
                string.Empty,
                string.Empty))
            .ToList();

        return new InventoryReportResult(summary, rows, movements, options, reportDate, string.Empty, dailyRows);
    }

    private async Task<List<InventoryDailyReportRow>> GetInventoryRangeRowsAsync(DateTime rangeStart, DateTime reportDate, ISet<string> itemIds)
    {
        var reportStart = rangeStart.Date;
        var reportEnd = reportDate.Date.AddDays(1);

        var allEditAudits = await _db.InventoryTransactions
            .AsNoTracking()
            .Where(item => itemIds.Contains(item.InventoryItemId) &&
                (item.Type == EditStockIn || item.Type == EditStockOut))
            .Select(item => new
            {
                item.Id,
                item.InventoryItemId,
                item.ReferenceNumber,
                item.Type,
                item.Quantity,
                item.BalanceAfter,
                item.Remarks,
                item.TransactionDate,
                item.ItemName,
                EquipmentId = item.InventoryItem == null ? string.Empty : item.InventoryItem.EquipmentId,
                EquipmentName = item.InventoryItem == null || item.InventoryItem.Equipment == null ? item.ItemName : item.InventoryItem.Equipment.EquipmentName,
                Description = item.InventoryItem == null || item.InventoryItem.Equipment == null ? string.Empty : item.InventoryItem.Equipment.Description ?? string.Empty
            })
            .ToListAsync();

        var stockInEditDeltas = allEditAudits
            .Where(item => item.Type.Equals(EditStockIn, StringComparison.OrdinalIgnoreCase))
            .GroupBy(item => (item.InventoryItemId, item.ReferenceNumber), new InventoryReferenceComparer())
            .ToDictionary(
                group => group.Key,
                group => group.Sum(item => EditDelta(item.Remarks)),
                new InventoryReferenceComparer());

        var stockOutEditDeltas = allEditAudits
            .Where(item => item.Type.Equals(EditStockOut, StringComparison.OrdinalIgnoreCase))
            .GroupBy(item => (item.InventoryItemId, item.ReferenceNumber), new InventoryReferenceComparer())
            .ToDictionary(
                group => group.Key,
                group => group.Sum(item => EditDelta(item.Remarks)),
                new InventoryReferenceComparer());

        var stockInRows = await _db.StockInItems
            .AsNoTracking()
            .Where(item => itemIds.Contains(item.InventoryItemId) &&
                item.StockInHeader != null &&
                item.StockInHeader.DeliveryDate < reportEnd)
            .Select(item => new
            {
                item.Id,
                item.InventoryItemId,
                item.EquipmentId,
                EquipmentName = item.InventoryItem == null || item.InventoryItem.Equipment == null ? item.EquipmentNameSnapshot : item.InventoryItem.Equipment.EquipmentName,
                Description = item.InventoryItem == null || item.InventoryItem.Equipment == null ? string.Empty : item.InventoryItem.Equipment.Description ?? string.Empty,
                item.Quantity,
                item.BalanceAfter,
                StockNumber = item.StockInHeader!.StockNumber,
                item.StockInHeader.DeliveryDate,
                item.StockInHeader.CreatedDate
            })
            .ToListAsync();

        var stockInEvents = stockInRows
            .Select(item =>
            {
                var originalQuantity = item.Quantity - stockInEditDeltas.GetValueOrDefault((item.InventoryItemId, item.StockNumber));
                return new DailyLedgerEvent(
                    StockInItemSource,
                    item.Id,
                    item.InventoryItemId,
                    item.EquipmentId,
                    item.EquipmentName,
                    item.Description,
                    StockIn,
                    Math.Max(0, originalQuantity),
                    item.BalanceAfter,
                    string.Empty,
                    item.DeliveryDate,
                    item.CreatedDate,
                    item.Id);
            })
            .ToList();

        var movementRows = await _db.InventoryTransactions
            .AsNoTracking()
            .Where(item => itemIds.Contains(item.InventoryItemId) &&
                item.TransactionDate < reportEnd &&
                item.Type != StockIn)
            .Select(item => new
            {
                item.Id,
                item.InventoryItemId,
                EquipmentId = item.InventoryItem == null ? string.Empty : item.InventoryItem.EquipmentId,
                EquipmentName = item.InventoryItem == null || item.InventoryItem.Equipment == null ? item.ItemName : item.InventoryItem.Equipment.EquipmentName,
                Description = item.InventoryItem == null || item.InventoryItem.Equipment == null ? string.Empty : item.InventoryItem.Equipment.Description ?? string.Empty,
                item.Type,
                item.Quantity,
                item.BalanceAfter,
                item.Remarks,
                item.ReferenceNumber,
                item.TransactionDate
            })
            .ToListAsync();

        var movementEvents = movementRows
            .Select(item =>
            {
                var quantity = item.Type.Equals(StockOut, StringComparison.OrdinalIgnoreCase)
                    ? item.Quantity - stockOutEditDeltas.GetValueOrDefault((item.InventoryItemId, item.ReferenceNumber))
                    : item.Quantity;
                return new DailyLedgerEvent(
                    InventoryTransactionSource,
                    item.Id,
                    item.InventoryItemId,
                    item.EquipmentId,
                    item.EquipmentName,
                    item.Description,
                    item.Type,
                    Math.Max(0, quantity),
                    item.BalanceAfter,
                    item.Remarks,
                    item.TransactionDate,
                    item.TransactionDate,
                    item.Id);
            })
            .ToList();

        var allEvents = stockInEvents
            .Concat(movementEvents)
            .OrderBy(item => item.EffectiveDate.Date)
            .ThenBy(item => item.CreatedDate)
            .ThenBy(item => item.SourceKind)
            .ThenBy(item => item.SortId)
            .ToList();

        var balances = itemIds.ToDictionary(item => item, _ => 0L, StringComparer.OrdinalIgnoreCase);
        var metadata = itemIds.ToDictionary(item => item, _ => new DailyInventoryMetadata(), StringComparer.OrdinalIgnoreCase);

        foreach (var ledgerEvent in allEvents.Where(item => item.EffectiveDate.Date < reportStart))
        {
            var previous = balances.TryGetValue(ledgerEvent.InventoryItemId, out var current) ? current : 0L;
            balances[ledgerEvent.InventoryItemId] = ApplyDailyLedgerEvent(ledgerEvent, previous);
            UpdateDailyInventoryMetadata(metadata, ledgerEvent);
        }

        var eventsByDate = allEvents
            .Where(item => item.EffectiveDate >= reportStart && item.EffectiveDate < reportEnd)
            .GroupBy(item => item.EffectiveDate.Date)
            .ToDictionary(group => group.Key, group => group.ToList());

        var rows = new List<InventoryDailyReportRow>();
        foreach (var currentDate in eventsByDate.Keys.OrderBy(item => item))
        {
            var daily = new Dictionary<string, DailyInventoryAccumulator>(StringComparer.OrdinalIgnoreCase);

            if (eventsByDate.TryGetValue(currentDate, out var dayEvents))
            {
                foreach (var ledgerEvent in dayEvents)
                {
                    var previous = balances.TryGetValue(ledgerEvent.InventoryItemId, out var current) ? current : 0L;
                    if (!daily.TryGetValue(ledgerEvent.InventoryItemId, out var accumulator))
                    {
                        accumulator = new DailyInventoryAccumulator(currentDate, ledgerEvent.InventoryItemId)
                        {
                            PreviousQuantity = previous
                        };
                        daily[ledgerEvent.InventoryItemId] = accumulator;
                    }

                    accumulator.EquipmentId = string.IsNullOrWhiteSpace(accumulator.EquipmentId) ? ledgerEvent.EquipmentId : accumulator.EquipmentId;
                    accumulator.EquipmentName = string.IsNullOrWhiteSpace(accumulator.EquipmentName) ? ledgerEvent.EquipmentName : accumulator.EquipmentName;
                    accumulator.Description = string.IsNullOrWhiteSpace(accumulator.Description) ? ledgerEvent.Description : accumulator.Description;

                    var next = ApplyDailyLedgerEvent(ledgerEvent, previous);
                    AddDailyMovement(accumulator, ledgerEvent, previous, next);
                    balances[ledgerEvent.InventoryItemId] = next;
                    UpdateDailyInventoryMetadata(metadata, ledgerEvent);
                }
            }

            rows.AddRange(daily.Values.Select(item =>
            {
                metadata.TryGetValue(item.InventoryId, out var itemMetadata);
                var previous = item.PreviousQuantity ?? 0;
                var ending = previous + item.StockIn - item.StockOut + item.Adjustment;
                return new InventoryDailyReportRow(
                    item.ReportDate,
                    item.InventoryId,
                    string.IsNullOrWhiteSpace(item.EquipmentId) ? itemMetadata?.EquipmentId ?? string.Empty : item.EquipmentId,
                    string.IsNullOrWhiteSpace(item.EquipmentName) ? itemMetadata?.EquipmentName ?? string.Empty : item.EquipmentName,
                    string.IsNullOrWhiteSpace(item.Description) ? itemMetadata?.Description ?? string.Empty : item.Description,
                    previous,
                    item.StockIn,
                    item.StockOut,
                    item.Adjustment,
                    ending);
            }));
        }

        return rows;
    }

    public async Task<StockReportMutationResult> UpdateDeliveryAsync(StockReportEditRequest request, string? userName, int? userId = null, string? authorisedBy = null)
    {
        var type = Normalize(request.TransactionType);
        return type.Equals(StockIn, StringComparison.OrdinalIgnoreCase)
            ? await UpdateStockInAsync(request, userName, userId, authorisedBy)
            : type.Equals(StockOut, StringComparison.OrdinalIgnoreCase)
                ? await UpdateStockOutAsync(request, userName, userId, authorisedBy)
                : new StockReportMutationResult(false, "Only Stock In and Stock Out transactions can be edited.");
    }

    public async Task<StockReportMutationResult> DeleteDeliveryAsync(string deliveryReference, string transactionType, string? userName, int? userId = null)
    {
        var type = Normalize(transactionType);
        return type.Equals(StockIn, StringComparison.OrdinalIgnoreCase)
            ? await VoidStockInAsync(deliveryReference, userName, userId)
            : type.Equals(StockOut, StringComparison.OrdinalIgnoreCase)
                ? await VoidStockOutAsync(deliveryReference, userName, userId)
                : new StockReportMutationResult(false, "Only Stock In and Stock Out transactions can be deleted.");
    }

    private async Task<StockReportMutationResult> UpdateStockInAsync(StockReportEditRequest request, string? userName, int? userId, string? authorisedBy)
    {
        var validation = ValidateEditRequest(request);
        if (!string.IsNullOrWhiteSpace(validation)) return Failure(validation);

        await using var transaction = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        try
        {
            var reference = Normalize(request.DeliveryReference);
            var header = await _db.StockInHeaders
                .Include(item => item.Items)
                    .ThenInclude(item => item.InventoryItem)
                        .ThenInclude(item => item!.Equipment)
                .SingleOrDefaultAsync(item => item.StockNumber == reference && item.Status != Models.StockInStatuses.Voided);
            if (header is null) return Failure("The selected Stock In transaction was not found.");

            var requested = NormalizeEditItems(request.Items);
            var requestedIds = requested.Keys.ToList();
            var inventoryItems = await LoadInventoryItemsForUpdateAsync(requestedIds);
            if (inventoryItems.Count != requestedIds.Count) return Failure("One or more selected inventory items could not be found.");

            var original = header.Items.ToDictionary(item => item.InventoryItemId, StringComparer.OrdinalIgnoreCase);
            var hasQuantityChanges = original.Keys
                .Union(requested.Keys, StringComparer.OrdinalIgnoreCase)
                .Any(itemId =>
                {
                    var oldQuantity = original.TryGetValue(itemId, out var stockInItem) ? stockInItem.Quantity : 0;
                    var newQuantity = requested.TryGetValue(itemId, out var quantity) ? quantity : 0;
                    return oldQuantity != newQuantity;
                });
            if (!hasQuantityChanges) return Failure("No quantity changes were made.");

            foreach (var itemId in original.Keys.Union(requested.Keys, StringComparer.OrdinalIgnoreCase).ToList())
            {
                var oldQuantity = original.TryGetValue(itemId, out var stockInItem) ? stockInItem.Quantity : 0;
                var newQuantity = requested.TryGetValue(itemId, out var quantity) ? quantity : 0;
                var delta = newQuantity - oldQuantity;
                if (delta == 0) continue;

                var inventoryItem = stockInItem?.InventoryItem ?? inventoryItems.SingleOrDefault(item => item.Id == itemId);
                if (inventoryItem is null || inventoryItem.Equipment is null) return Failure("One or more selected inventory items could not be found.");
                var adjustedQuantity = inventoryItem.Quantity + delta;
                if (adjustedQuantity < 0)
                    return Failure($"Cannot reduce {inventoryItem.Equipment.EquipmentName} below zero while editing this Stock In transaction.");

                ApplyInventoryQuantity(inventoryItem, adjustedQuantity);

                if (newQuantity == 0 && stockInItem is not null)
                {
                    _db.StockInItems.Remove(stockInItem);
                }
                else if (stockInItem is not null)
                {
                    stockInItem.Quantity = newQuantity;
                    stockInItem.BalanceAfter = adjustedQuantity;
                }
                else
                {
                    _db.StockInItems.Add(new Models.StockInItem
                    {
                        StockInHeaderId = header.Id,
                        InventoryItemId = inventoryItem.Id,
                        EquipmentId = inventoryItem.EquipmentId,
                        EquipmentNameSnapshot = inventoryItem.Equipment.EquipmentName,
                        Quantity = newQuantity,
                        BalanceAfter = adjustedQuantity
                    });
                }

                AddAudit(inventoryItem, EditStockIn, Math.Abs(delta), adjustedQuantity, reference, userName, userId, authorisedBy,
                    $"Stock-in item edited from {oldQuantity} to {newQuantity}.");
            }

            header.DeliveryDate = request.DeliveryDate.Date;
            header.Supplier = NormalizeOptional(request.Supplier);
            header.LastUpdated = _clock.Now;
            await _db.SaveChangesAsync();
            await transaction.CommitAsync();
            return new StockReportMutationResult(true, $"Stock In {reference} updated successfully.");
        }
        catch (Exception ex) when (ex is DbUpdateException or InvalidOperationException or OverflowException)
        {
            await transaction.RollbackAsync();
            return Failure("The Stock In transaction could not be updated. Please reload and try again.");
        }
    }

    private async Task<StockReportMutationResult> UpdateStockOutAsync(StockReportEditRequest request, string? userName, int? userId, string? authorisedBy)
    {
        var validation = ValidateEditRequest(request);
        if (!string.IsNullOrWhiteSpace(validation)) return Failure(validation);

        await using var transaction = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        try
        {
            var reference = Normalize(request.DeliveryReference);
            var originals = await _db.InventoryTransactions
                .Include(item => item.InventoryItem)
                    .ThenInclude(item => item!.Equipment)
                .Where(item => !item.IsVoided && item.Type == StockOut && item.ReferenceNumber == reference)
                .ToListAsync();
            if (originals.Count == 0) return Failure("The selected Stock Out transaction was not found.");

            var requested = NormalizeEditItems(request.Items);
            var requestedIds = requested.Keys.ToList();
            var inventoryItems = await LoadInventoryItemsForUpdateAsync(requestedIds);
            if (inventoryItems.Count != requestedIds.Count) return Failure("One or more selected inventory items could not be found.");

            var original = originals.ToDictionary(item => item.InventoryItemId, StringComparer.OrdinalIgnoreCase);
            var hasQuantityChanges = original.Keys
                .Union(requested.Keys, StringComparer.OrdinalIgnoreCase)
                .Any(itemId =>
                {
                    var oldQuantity = original.TryGetValue(itemId, out var movement) ? movement.Quantity : 0;
                    var newQuantity = requested.TryGetValue(itemId, out var quantity) ? quantity : 0;
                    return oldQuantity != newQuantity;
                });
            if (!hasQuantityChanges) return Failure("No quantity changes were made.");

            foreach (var itemId in original.Keys.Union(requested.Keys, StringComparer.OrdinalIgnoreCase).ToList())
            {
                var oldQuantity = original.TryGetValue(itemId, out var movement) ? movement.Quantity : 0;
                var newQuantity = requested.TryGetValue(itemId, out var quantity) ? quantity : 0;
                var delta = newQuantity - oldQuantity;
                if (delta == 0) continue;

                var inventoryItem = movement?.InventoryItem ?? inventoryItems.SingleOrDefault(item => item.Id == itemId);
                if (inventoryItem is null || inventoryItem.Equipment is null) return Failure("One or more selected inventory items could not be found.");
                var adjustedQuantity = inventoryItem.Quantity - delta;
                if (adjustedQuantity < 0)
                    return Failure($"Stock out cannot exceed the available quantity for {inventoryItem.Equipment.EquipmentName}.");

                ApplyInventoryQuantity(inventoryItem, adjustedQuantity);

                if (newQuantity == 0 && movement is not null)
                {
                    movement.IsVoided = true;
                    movement.VoidedAt = _clock.Now;
                    movement.VoidedBy = UserName(userName);
                }
                else if (movement is not null)
                {
                    movement.Quantity = newQuantity;
                    movement.BalanceAfter = adjustedQuantity;
                    movement.TransactionDate = request.DeliveryDate.Date;
                }
                else
                {
                    _db.InventoryTransactions.Add(new Models.InventoryTransaction
                    {
                        InventoryItemId = inventoryItem.Id,
                        ItemName = inventoryItem.Equipment.EquipmentName,
                        Type = StockOut,
                        Quantity = newQuantity,
                        TransactionDate = request.DeliveryDate.Date,
                        UserName = UserName(userName),
                        CreatedByUserId = userId,
                        ReferenceNumber = reference,
                        Remarks = "Stock-out quantity issued.",
                        BalanceAfter = adjustedQuantity
                    });
                }

                AddAudit(inventoryItem, EditStockOut, Math.Abs(delta), adjustedQuantity, reference, userName, userId, authorisedBy,
                    $"Stock-out item edited from {oldQuantity} to {newQuantity}.");
            }

            await _db.SaveChangesAsync();
            await transaction.CommitAsync();
            return new StockReportMutationResult(true, $"Stock Out {reference} updated successfully.");
        }
        catch (Exception ex) when (ex is DbUpdateException or InvalidOperationException or OverflowException)
        {
            await transaction.RollbackAsync();
            return Failure("The Stock Out transaction could not be updated. Please reload and try again.");
        }
    }

    private async Task<StockReportMutationResult> VoidStockInAsync(string deliveryReference, string? userName, int? userId)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        try
        {
            var reference = Normalize(deliveryReference);
            var header = await _db.StockInHeaders
                .Include(item => item.Items)
                    .ThenInclude(item => item.InventoryItem)
                        .ThenInclude(item => item!.Equipment)
                .SingleOrDefaultAsync(item => item.StockNumber == reference && item.Status != Models.StockInStatuses.Voided);
            if (header is null) return Failure("The selected Stock In transaction was not found or was already voided.");

            foreach (var stockInItem in header.Items)
            {
                var inventoryItem = stockInItem.InventoryItem;
                if (inventoryItem is null || inventoryItem.Equipment is null) return Failure("One or more inventory records could not be found.");
                var adjustedQuantity = inventoryItem.Quantity - stockInItem.Quantity;
                if (adjustedQuantity < 0)
                    return Failure($"Stock In {reference} cannot be deleted because it would make {inventoryItem.Equipment.EquipmentName} negative.");
                ApplyInventoryQuantity(inventoryItem, adjustedQuantity);
                AddAudit(inventoryItem, VoidStockIn, stockInItem.Quantity, adjustedQuantity, reference, userName, userId, null,
                    "Stock-in transaction voided and inventory effect reversed.");
            }

            header.Status = Models.StockInStatuses.Voided;
            header.VoidedAt = _clock.Now;
            header.VoidedBy = UserName(userName);
            header.LastUpdated = _clock.Now;
            await _db.SaveChangesAsync();
            await transaction.CommitAsync();
            return new StockReportMutationResult(true, $"Stock In {reference} deleted successfully.");
        }
        catch (Exception ex) when (ex is DbUpdateException or InvalidOperationException or OverflowException)
        {
            await transaction.RollbackAsync();
            return Failure("The Stock In transaction could not be deleted. Please reload and try again.");
        }
    }

    private async Task<StockReportMutationResult> VoidStockOutAsync(string deliveryReference, string? userName, int? userId)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        try
        {
            var reference = Normalize(deliveryReference);
            var movements = await _db.InventoryTransactions
                .Include(item => item.InventoryItem)
                    .ThenInclude(item => item!.Equipment)
                .Where(item => !item.IsVoided && item.Type == StockOut && item.ReferenceNumber == reference)
                .ToListAsync();
            if (movements.Count == 0) return Failure("The selected Stock Out transaction was not found or was already voided.");

            foreach (var movement in movements)
            {
                var inventoryItem = movement.InventoryItem;
                if (inventoryItem is null || inventoryItem.Equipment is null) return Failure("One or more inventory records could not be found.");
                var adjustedQuantity = checked(inventoryItem.Quantity + movement.Quantity);
                ApplyInventoryQuantity(inventoryItem, adjustedQuantity);
                movement.IsVoided = true;
                movement.VoidedAt = _clock.Now;
                movement.VoidedBy = UserName(userName);
                AddAudit(inventoryItem, VoidStockOut, movement.Quantity, adjustedQuantity, reference, userName, userId, null,
                    "Stock-out transaction voided and inventory effect reversed.");
            }

            await _db.SaveChangesAsync();
            await transaction.CommitAsync();
            return new StockReportMutationResult(true, $"Stock Out {reference} deleted successfully.");
        }
        catch (Exception ex) when (ex is DbUpdateException or InvalidOperationException or OverflowException)
        {
            await transaction.RollbackAsync();
            return Failure("The Stock Out transaction could not be deleted. Please reload and try again.");
        }
    }

    private static IQueryable<Models.StockInHeader> ApplyHeaderFilters(IQueryable<Models.StockInHeader> query, StockReportFilter filter)
    {
        var selectedDateRange = GetStockReportDateRange(filter);
        if (selectedDateRange.HasValue)
        {
            var range = selectedDateRange.Value;
            query = query.Where(item => item.DeliveryDate >= range.Start && item.DeliveryDate < range.ExclusiveEnd);
        }

        var search = Normalize(filter.SearchTerm);
        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(item =>
                item.StockNumber.Contains(search) ||
                item.ReferenceNumber.Contains(search) ||
                (item.Supplier ?? string.Empty).Contains(search));
        }

        return query;
    }

    private static DateRange? GetStockReportDateRange(StockReportFilter filter)
    {
        if (filter.DateFrom.HasValue || filter.DateTo.HasValue)
        {
            var start = (filter.DateFrom ?? DateTime.MinValue).Date;
            var end = filter.DateTo.HasValue ? filter.DateTo.Value.Date.AddDays(1) : DateTime.MaxValue;
            return new DateRange(start, end);
        }

        return GetSelectedDateRange(filter.DeliveryDate);
    }

    private async Task<List<Models.InventoryItem>> LoadInventoryItemsForUpdateAsync(IReadOnlyCollection<string> itemIds) =>
        await _db.InventoryItems
            .Include(item => item.Equipment)
            .Where(item => itemIds.Contains(item.Id) && !item.IsDeleted)
            .ToListAsync();

    private static List<Models.InventoryItem> ApplyInventoryFilters(IEnumerable<Models.InventoryItem> items, InventoryReportFilter filter)
    {
        var query = items;
        var itemId = Normalize(filter.InventoryItemId);
        if (!string.IsNullOrWhiteSpace(itemId))
            query = query.Where(item => item.Id.Equals(itemId, StringComparison.OrdinalIgnoreCase));

        var status = Normalize(filter.StockStatus);
        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(item => Models.InventoryStockStatus.Matches(item.Quantity, item.MinimumStockLevel, status));

        var search = Normalize(filter.SearchTerm);
        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(item =>
                item.Id.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                item.EquipmentId.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                (item.Equipment?.EquipmentName ?? item.ItemName).Contains(search, StringComparison.OrdinalIgnoreCase) ||
                (item.Equipment?.Description ?? string.Empty).Contains(search, StringComparison.OrdinalIgnoreCase));
        }

        return query.ToList();
    }

    private async Task<List<InventoryReportMovementRow>> GetInventoryMovementRowsAsync(InventoryReportFilter filter, ISet<string> itemIds)
    {
        var dateRange = GetInventoryReportDateRange(filter.DateFrom, filter.DateTo);
        var type = Normalize(filter.TransactionType);
        var rows = new List<InventoryReportMovementRow>();

        if (string.IsNullOrWhiteSpace(type) || type.Equals(StockIn, StringComparison.OrdinalIgnoreCase))
        {
            var stockInQuery = _db.StockInItems
                .AsNoTracking()
                .Include(item => item.StockInHeader)
                .Include(item => item.InventoryItem)
                    .ThenInclude(item => item!.Equipment)
                .Where(item => itemIds.Contains(item.InventoryItemId) &&
                    item.StockInHeader != null &&
                    item.StockInHeader.Status != Models.StockInStatuses.Voided);

            if (dateRange.HasValue)
            {
                var range = dateRange.Value;
                stockInQuery = stockInQuery.Where(item => item.StockInHeader!.DeliveryDate >= range.Start && item.StockInHeader.DeliveryDate < range.ExclusiveEnd);
            }

            rows.AddRange(await stockInQuery
                .Select(item => new
                {
                    item.InventoryItemId,
                    EquipmentName = item.InventoryItem == null || item.InventoryItem.Equipment == null ? item.EquipmentNameSnapshot : item.InventoryItem.Equipment.EquipmentName,
                    Description = item.InventoryItem == null || item.InventoryItem.Equipment == null ? string.Empty : item.InventoryItem.Equipment.Description ?? string.Empty,
                    item.Quantity,
                    item.BalanceAfter,
                    Date = item.StockInHeader!.DeliveryDate,
                    Supplier = item.StockInHeader.Supplier ?? string.Empty,
                    PerformedBy = item.StockInHeader.CreatedBy,
                    PerformedByUserRole = item.StockInHeader.CreatedByUser == null ? null : item.StockInHeader.CreatedByUser.Role,
                    Notes = item.StockInHeader.Remarks
                })
                .ToListAsync()
                .ContinueWith(task => task.Result.Select(item => new InventoryReportMovementRow(
                    item.Date,
                    item.InventoryItemId,
                    item.EquipmentName,
                    item.Description,
                    StockIn,
                    item.Quantity,
                    Math.Max(0, item.BalanceAfter - item.Quantity),
                    item.BalanceAfter,
                    item.Supplier,
                    DisplayName(item.PerformedByUserRole, item.PerformedBy),
                    item.Notes)).ToList()));
        }

        var movementQuery = _db.InventoryTransactions
            .AsNoTracking()
            .Include(item => item.InventoryItem)
                .ThenInclude(item => item!.Equipment)
            .Where(item => itemIds.Contains(item.InventoryItemId) && !item.IsVoided);

        movementQuery = ApplyInventoryMovementTypeFilter(movementQuery, type);
        if (dateRange.HasValue)
        {
            var range = dateRange.Value;
            movementQuery = movementQuery.Where(item => item.TransactionDate >= range.Start && item.TransactionDate < range.ExclusiveEnd);
        }

        var movementRows = await movementQuery
            .Select(item => new
            {
                item.InventoryItemId,
                EquipmentName = item.InventoryItem == null || item.InventoryItem.Equipment == null ? item.ItemName : item.InventoryItem.Equipment.EquipmentName,
                Description = item.InventoryItem == null || item.InventoryItem.Equipment == null ? string.Empty : item.InventoryItem.Equipment.Description ?? string.Empty,
                item.Type,
                item.Quantity,
                item.BalanceAfter,
                item.Remarks,
                item.TransactionDate,
                item.UserName,
                CreatedByUserRole = item.CreatedByUser == null ? null : item.CreatedByUser.Role
            })
            .ToListAsync();

        rows.AddRange(movementRows.Select(item =>
        {
            var previous = CalculatePreviousQuantity(item.Type, item.Quantity, item.BalanceAfter, item.Remarks);
            return new InventoryReportMovementRow(
                item.TransactionDate,
                item.InventoryItemId,
                item.EquipmentName,
                item.Description,
                DisplayTransactionType(item.Type),
                item.Quantity,
                previous,
                ApplyHistoricalEvent(new HistoricalLedgerEvent(string.Empty, 0, item.InventoryItemId, item.Type, item.Quantity, item.BalanceAfter, item.Remarks, item.TransactionDate, item.TransactionDate, 0), previous),
                string.Empty,
                DisplayName(item.CreatedByUserRole, item.UserName),
                item.Remarks);
        }));

        return rows
            .OrderByDescending(item => item.TransactionDate)
            .ThenBy(item => item.EquipmentName)
            .ToList();
    }

    private static IQueryable<Models.InventoryTransaction> ApplyInventoryMovementTypeFilter(
        IQueryable<Models.InventoryTransaction> query,
        string transactionType)
    {
        if (string.IsNullOrWhiteSpace(transactionType)) return query;
        if (transactionType.Equals(StockIn, StringComparison.OrdinalIgnoreCase))
            return query.Where(item => item.Type == "__NoInventoryTransactionStockIn__");
        return ApplyTransactionTypeFilter(query, transactionType);
    }

    private static long ApplyDailyLedgerEvent(DailyLedgerEvent ledgerEvent, long previousQuantity)
    {
        if (ledgerEvent.Type.Equals(InitialStock, StringComparison.OrdinalIgnoreCase) ||
            ledgerEvent.Type.Equals(StockIn, StringComparison.OrdinalIgnoreCase) ||
            ledgerEvent.Type.Equals("Adjustment Increase", StringComparison.OrdinalIgnoreCase) ||
            ledgerEvent.Type.Equals(VoidStockOut, StringComparison.OrdinalIgnoreCase))
            return checked(previousQuantity + ledgerEvent.Quantity);

        if (ledgerEvent.Type.Equals(StockOut, StringComparison.OrdinalIgnoreCase) ||
            ledgerEvent.Type.Equals("Adjustment Decrease", StringComparison.OrdinalIgnoreCase) ||
            ledgerEvent.Type.Equals(VoidStockIn, StringComparison.OrdinalIgnoreCase))
            return Math.Max(0, previousQuantity - ledgerEvent.Quantity);

        if (ledgerEvent.Type.Equals("Exact Quantity Adjustment", StringComparison.OrdinalIgnoreCase) ||
            ledgerEvent.Type.Equals("Inventory Edited", StringComparison.OrdinalIgnoreCase))
        {
            var storedNewQuantity = TryReadQuantityFromRemarks(ledgerEvent.Remarks, "New");
            return storedNewQuantity ?? ledgerEvent.BalanceAfter;
        }

        var editQuantities = TryReadEditQuantities(ledgerEvent.Remarks);
        if (ledgerEvent.Type.Equals(EditStockIn, StringComparison.OrdinalIgnoreCase) && editQuantities.HasValue)
            return checked(previousQuantity + editQuantities.Value.NewQuantity - editQuantities.Value.OldQuantity);

        if (ledgerEvent.Type.Equals(EditStockOut, StringComparison.OrdinalIgnoreCase) && editQuantities.HasValue)
            return checked(previousQuantity - (editQuantities.Value.NewQuantity - editQuantities.Value.OldQuantity));

        return ledgerEvent.BalanceAfter;
    }

    private static void AddDailyMovement(DailyInventoryAccumulator accumulator, DailyLedgerEvent ledgerEvent, long previous, long next)
    {
        if (ledgerEvent.Type.Equals(InitialStock, StringComparison.OrdinalIgnoreCase) ||
            ledgerEvent.Type.Equals(StockIn, StringComparison.OrdinalIgnoreCase))
        {
            accumulator.StockIn += ledgerEvent.Quantity;
            return;
        }

        if (ledgerEvent.Type.Equals(StockOut, StringComparison.OrdinalIgnoreCase))
        {
            accumulator.StockOut += ledgerEvent.Quantity;
            return;
        }

        accumulator.Adjustment += next - previous;
    }

    private static void UpdateDailyInventoryMetadata(Dictionary<string, DailyInventoryMetadata> metadataByItem, DailyLedgerEvent ledgerEvent)
    {
        if (!metadataByItem.TryGetValue(ledgerEvent.InventoryItemId, out var metadata))
        {
            metadata = new DailyInventoryMetadata();
            metadataByItem[ledgerEvent.InventoryItemId] = metadata;
        }

        metadata.EquipmentId = string.IsNullOrWhiteSpace(ledgerEvent.EquipmentId) ? metadata.EquipmentId : ledgerEvent.EquipmentId;
        metadata.EquipmentName = string.IsNullOrWhiteSpace(ledgerEvent.EquipmentName) ? metadata.EquipmentName : ledgerEvent.EquipmentName;
        metadata.Description = string.IsNullOrWhiteSpace(ledgerEvent.Description) ? metadata.Description : ledgerEvent.Description;
    }

    private static bool IsStockInTotalType(InventoryReportMovementRow row) =>
        row.TransactionType.Equals(StockIn, StringComparison.OrdinalIgnoreCase);

    private static bool IsAdjustmentReportType(InventoryReportMovementRow row) =>
        row.TransactionType.Equals("Adjust Stock", StringComparison.OrdinalIgnoreCase) ||
        row.TransactionType.Equals("Inventory Edited", StringComparison.OrdinalIgnoreCase);

    private static DateRange? GetInventoryReportDateRange(DateTime? from, DateTime? to)
    {
        if (!from.HasValue && !to.HasValue) return null;
        var start = (from ?? DateTime.MinValue).Date;
        var end = to.HasValue ? to.Value.Date.AddDays(1) : DateTime.MaxValue;
        return new DateRange(start, end);
    }

    private string ValidateEditRequest(StockReportEditRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.DeliveryReference)) return "Stock number is required.";
        if (request.DeliveryDate == default) return "Delivery date is required.";
        if (request.DeliveryDate.Date > _clock.Today) return "Delivery Date cannot be in the future.";
        if (request.Items.Count == 0) return "At least one inventory item is required.";
        if (request.Items.Any(item => string.IsNullOrWhiteSpace(item.InventoryItemId))) return "Select an inventory item for every row.";
        if (request.Items.Any(item => item.Quantity < 1)) return "Quantity must be greater than 0.";

        var duplicateItem = request.Items
            .Select(item => Normalize(item.InventoryItemId))
            .GroupBy(itemId => itemId, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(group => group.Count() > 1);
        return duplicateItem is null ? string.Empty : "Duplicate equipment rows are not allowed in the same transaction.";
    }

    private static Dictionary<string, int> NormalizeEditItems(IEnumerable<StockReportEditItemRequest> items) => items
        .Where(item => !string.IsNullOrWhiteSpace(item.InventoryItemId) && item.Quantity > 0)
        .ToDictionary(item => Normalize(item.InventoryItemId), item => item.Quantity, StringComparer.OrdinalIgnoreCase);

    private void ApplyInventoryQuantity(Models.InventoryItem item, int quantity)
    {
        if (quantity < 0) throw new InvalidOperationException("Quantity cannot be negative.");
        item.Quantity = quantity;
        item.UpdatedAt = _clock.Now;
        item.Equipment!.SetTotalQuantityFromInventory(quantity);
    }

    private void AddAudit(
        Models.InventoryItem item,
        string type,
        int quantity,
        int balanceAfter,
        string reference,
        string? userName,
        int? userId,
        string? authorisedBy,
        string remarks)
    {
        var initiator = UserName(userName);
        var authorizer = string.IsNullOrWhiteSpace(authorisedBy) ? initiator : StaffDisplayName.ForAuditValue(authorisedBy);
        var auditRemarks = authorizer.Equals(initiator, StringComparison.OrdinalIgnoreCase)
            ? $"{remarks} Authorization: Admin Role."
            : $"{remarks} Authorization: Admin PIN. Authorised by: {authorizer}.";
        _db.InventoryTransactions.Add(new Models.InventoryTransaction
        {
            InventoryItemId = item.Id,
            ItemName = item.Equipment?.EquipmentName ?? item.ItemName,
            Type = type,
            Quantity = Math.Max(0, quantity),
            TransactionDate = _clock.Now,
            UserName = initiator,
            CreatedByUserId = userId,
            ReferenceNumber = reference,
            Purpose = string.Empty,
            IssuedTo = string.Empty,
            Remarks = auditRemarks,
            BalanceAfter = balanceAfter
        });
    }

    private async Task<Dictionary<(string SourceKind, long SourceId), HistoricalBalance>> CalculateHistoricalBalancesAsync(
        IReadOnlyList<HistoricalLedgerEvent> targetEvents)
    {
        if (targetEvents.Count == 0) return new Dictionary<(string SourceKind, long SourceId), HistoricalBalance>();

        var inventoryItemIds = targetEvents
            .Select(item => item.InventoryItemId)
            .Where(item => !string.IsNullOrWhiteSpace(item))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (inventoryItemIds.Count == 0) return new Dictionary<(string SourceKind, long SourceId), HistoricalBalance>();

        var cutoff = GetLedgerCutoff(targetEvents);
        var stockInEvents = await _db.StockInItems
            .AsNoTracking()
            .Where(item => inventoryItemIds.Contains(item.InventoryItemId) &&
                item.StockInHeader != null &&
                item.StockInHeader.DeliveryDate < cutoff)
            .Select(item => new HistoricalLedgerEvent(
                StockInItemSource,
                item.Id,
                item.InventoryItemId,
                StockIn,
                item.Quantity,
                item.BalanceAfter,
                string.Empty,
                item.StockInHeader!.DeliveryDate,
                item.StockInHeader.CreatedDate,
                item.Id))
            .ToListAsync();

        var movementEvents = await _db.InventoryTransactions
            .AsNoTracking()
            .Where(item => inventoryItemIds.Contains(item.InventoryItemId) &&
                item.TransactionDate < cutoff &&
                item.Type != StockIn)
            .Select(item => new HistoricalLedgerEvent(
                InventoryTransactionSource,
                item.Id,
                item.InventoryItemId,
                item.Type,
                item.Quantity,
                item.BalanceAfter,
                item.Remarks,
                item.TransactionDate,
                item.TransactionDate,
                item.Id))
            .ToListAsync();

        var targetKeys = targetEvents
            .Select(item => (item.SourceKind, item.SourceId))
            .ToHashSet();
        var balances = inventoryItemIds.ToDictionary(item => item, _ => 0, StringComparer.OrdinalIgnoreCase);
        var snapshots = new Dictionary<(string SourceKind, long SourceId), HistoricalBalance>();

        foreach (var ledgerEvent in stockInEvents.Concat(movementEvents)
            .OrderBy(item => item.EffectiveDate.Date)
            .ThenBy(item => item.CreatedDate)
            .ThenBy(item => item.SourceKind)
            .ThenBy(item => item.SortId))
        {
            var previousQuantity = balances.TryGetValue(ledgerEvent.InventoryItemId, out var currentQuantity)
                ? currentQuantity
                : 0;
            var newQuantity = ApplyHistoricalEvent(ledgerEvent, previousQuantity);
            balances[ledgerEvent.InventoryItemId] = newQuantity;

            var key = (ledgerEvent.SourceKind, ledgerEvent.SourceId);
            if (targetKeys.Contains(key))
                snapshots[key] = new HistoricalBalance(previousQuantity, newQuantity);
        }

        return snapshots;
    }

    private static IQueryable<Models.InventoryTransaction> ApplyTransactionTypeFilter(
        IQueryable<Models.InventoryTransaction> query,
        string transactionType)
    {
        if (string.IsNullOrWhiteSpace(transactionType)) return query;

        return transactionType.Equals("Adjust Stock", StringComparison.OrdinalIgnoreCase)
            ? query.Where(item => item.Type == "Adjustment Increase" ||
                item.Type == "Adjustment Decrease" ||
                item.Type == "Exact Quantity Adjustment" ||
                item.Type == "Adjust Stock")
            : query.Where(item => item.Type == transactionType);
    }

    private static int? TryReadQuantityFromRemarks(string remarks, string label)
    {
        if (string.IsNullOrWhiteSpace(remarks)) return null;
        var match = Regex.Match(
            remarks,
            $@"\b{Regex.Escape(label)}\s+quantity:\s*(?<quantity>\d+)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        return match.Success && int.TryParse(match.Groups["quantity"].Value, out var quantity) ? quantity : null;
    }

    private static (int OldQuantity, int NewQuantity)? TryReadEditQuantities(string remarks)
    {
        if (string.IsNullOrWhiteSpace(remarks)) return null;
        var match = Regex.Match(
            remarks,
            @"\bedited\s+from\s+(?<old>\d+)\s+to\s+(?<new>\d+)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        return match.Success &&
            int.TryParse(match.Groups["old"].Value, out var oldQuantity) &&
            int.TryParse(match.Groups["new"].Value, out var newQuantity)
            ? (oldQuantity, newQuantity)
            : null;
    }

    private static int EditDelta(string remarks)
    {
        var editQuantities = TryReadEditQuantities(remarks);
        return editQuantities.HasValue
            ? editQuantities.Value.NewQuantity - editQuantities.Value.OldQuantity
            : 0;
    }

    private static int ApplyHistoricalEvent(HistoricalLedgerEvent ledgerEvent, int previousQuantity)
    {
        if (ledgerEvent.Type.Equals(InitialStock, StringComparison.OrdinalIgnoreCase) ||
            ledgerEvent.Type.Equals(StockIn, StringComparison.OrdinalIgnoreCase) ||
            ledgerEvent.Type.Equals("Adjustment Increase", StringComparison.OrdinalIgnoreCase) ||
            ledgerEvent.Type.Equals(VoidStockOut, StringComparison.OrdinalIgnoreCase))
            return checked(previousQuantity + ledgerEvent.Quantity);

        if (ledgerEvent.Type.Equals(StockOut, StringComparison.OrdinalIgnoreCase) ||
            ledgerEvent.Type.Equals("Adjustment Decrease", StringComparison.OrdinalIgnoreCase) ||
            ledgerEvent.Type.Equals(VoidStockIn, StringComparison.OrdinalIgnoreCase))
            return Math.Max(0, previousQuantity - ledgerEvent.Quantity);

        if (ledgerEvent.Type.Equals("Exact Quantity Adjustment", StringComparison.OrdinalIgnoreCase) ||
            ledgerEvent.Type.Equals("Inventory Edited", StringComparison.OrdinalIgnoreCase))
        {
            var storedNewQuantity = TryReadQuantityFromRemarks(ledgerEvent.Remarks, "New");
            return storedNewQuantity ?? ledgerEvent.BalanceAfter;
        }

        var editQuantities = TryReadEditQuantities(ledgerEvent.Remarks);
        if (ledgerEvent.Type.Equals(EditStockIn, StringComparison.OrdinalIgnoreCase) && editQuantities.HasValue)
            return checked(previousQuantity + editQuantities.Value.NewQuantity - editQuantities.Value.OldQuantity);

        if (ledgerEvent.Type.Equals(EditStockOut, StringComparison.OrdinalIgnoreCase) && editQuantities.HasValue)
            return checked(previousQuantity - (editQuantities.Value.NewQuantity - editQuantities.Value.OldQuantity));

        return ledgerEvent.BalanceAfter;
    }

    private static int CalculatePreviousQuantity(string type, int quantity, int balanceAfter, string remarks)
    {
        var storedPreviousQuantity = TryReadQuantityFromRemarks(remarks, "Previous");
        if (storedPreviousQuantity.HasValue) return storedPreviousQuantity.Value;

        if (type.Equals(StockOut, StringComparison.OrdinalIgnoreCase) ||
            type.Equals("Adjustment Decrease", StringComparison.OrdinalIgnoreCase) ||
            type.Equals(VoidStockIn, StringComparison.OrdinalIgnoreCase))
            return balanceAfter + quantity;

        if (type.Equals(InitialStock, StringComparison.OrdinalIgnoreCase) ||
            type.Equals(StockIn, StringComparison.OrdinalIgnoreCase))
            return Math.Max(0, balanceAfter - quantity);

        if (type.Equals("Adjustment Increase", StringComparison.OrdinalIgnoreCase) ||
            type.Equals(VoidStockOut, StringComparison.OrdinalIgnoreCase))
            return Math.Max(0, balanceAfter - quantity);

        return balanceAfter;
    }

    private static HistoricalBalance BuildFallbackBalance(string type, int quantity, int balanceAfter, string remarks)
    {
        var previousQuantity = CalculatePreviousQuantity(type, quantity, balanceAfter, remarks);
        return new HistoricalBalance(previousQuantity, ApplyHistoricalEvent(
            new HistoricalLedgerEvent(
                string.Empty,
                0,
                string.Empty,
                type,
                quantity,
                balanceAfter,
                remarks,
                DateTime.MinValue,
                DateTime.MinValue,
                0),
            previousQuantity));
    }

    private static DateRange? GetSelectedDateRange(DateTime? selectedDate)
    {
        if (!selectedDate.HasValue) return null;

        var start = selectedDate.Value.Date;
        return new DateRange(start, start.AddDays(1));
    }

    private static DateTime GetLedgerCutoff(IReadOnlyList<HistoricalLedgerEvent> targetEvents) =>
        targetEvents.Max(item => item.EffectiveDate).Date.AddDays(1);

    private static string DisplayTransactionType(string type) =>
        type.Contains("Adjustment", StringComparison.OrdinalIgnoreCase) ? "Adjust Stock" : type;

    private static string FormatItemPreview(string equipmentName, string description, int quantity)
    {
        var displayName = string.IsNullOrWhiteSpace(description)
            ? equipmentName
            : $"{equipmentName} - {description}";
        return $"{displayName} ({quantity})";
    }

    private static StockReportMutationResult Failure(string message) => new(false, message);
    private static string UserName(string? userName) => StaffDisplayName.ForInventoryAuditValue(userName);
    private static string DisplayName(string? role, string? legacyName, IEnumerable<Models.User>? users = null)
        => StaffDisplayName.ForStockReportRole(null, role ?? legacyName, users);

    private static string Normalize(string? value) => value?.Trim() ?? string.Empty;
    private static string? NormalizeOptional(string? value)
    {
        var normalized = Normalize(value);
        return string.IsNullOrWhiteSpace(normalized) ? null : normalized;
    }

    private sealed record HistoricalLedgerEvent(
        string SourceKind,
        long SourceId,
        string InventoryItemId,
        string Type,
        int Quantity,
        int BalanceAfter,
        string Remarks,
        DateTime EffectiveDate,
        DateTime CreatedDate,
        long SortId);

    private sealed record HistoricalBalance(int PreviousQuantity, int NewQuantity);
    private sealed record DailyLedgerEvent(
        string SourceKind,
        long SourceId,
        string InventoryItemId,
        string EquipmentId,
        string EquipmentName,
        string Description,
        string Type,
        int Quantity,
        int BalanceAfter,
        string Remarks,
        DateTime EffectiveDate,
        DateTime CreatedDate,
        long SortId);

    private sealed class InventoryReferenceComparer : IEqualityComparer<(string InventoryItemId, string ReferenceNumber)>
    {
        public bool Equals((string InventoryItemId, string ReferenceNumber) x, (string InventoryItemId, string ReferenceNumber) y) =>
            string.Equals(x.InventoryItemId, y.InventoryItemId, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(x.ReferenceNumber, y.ReferenceNumber, StringComparison.OrdinalIgnoreCase);

        public int GetHashCode((string InventoryItemId, string ReferenceNumber) obj) =>
            HashCode.Combine(
                StringComparer.OrdinalIgnoreCase.GetHashCode(obj.InventoryItemId ?? string.Empty),
                StringComparer.OrdinalIgnoreCase.GetHashCode(obj.ReferenceNumber ?? string.Empty));
    }

    private sealed class DailyInventoryAccumulator
    {
        public DailyInventoryAccumulator(DateTime reportDate, string inventoryId)
        {
            ReportDate = reportDate;
            InventoryId = inventoryId;
        }

        public DateTime ReportDate { get; }
        public string InventoryId { get; }
        public string EquipmentId { get; set; } = string.Empty;
        public string EquipmentName { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public long? PreviousQuantity { get; set; }
        public long StockIn { get; set; }
        public long StockOut { get; set; }
        public long Adjustment { get; set; }
    }

    private sealed class DailyInventoryMetadata
    {
        public string EquipmentId { get; set; } = string.Empty;
        public string EquipmentName { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
    }

    private readonly record struct DateRange(DateTime Start, DateTime ExclusiveEnd);
}
