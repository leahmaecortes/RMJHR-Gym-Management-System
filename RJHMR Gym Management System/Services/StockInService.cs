using System.Data;
using Microsoft.EntityFrameworkCore;
using RJHMR_Gym_Management_System.Data;
using RJHMR_Gym_Management_System.Models;

namespace RJHMR_Gym_Management_System.Services;

public sealed class StockInService : IStockInService
{
    private readonly ApplicationDbContext _db;

    public StockInService(ApplicationDbContext db) => _db = db;

    public async Task<StockInOperationResult> CreateDeliveryAsync(InventoryStockInForm form, string? userName)
    {
        var validationMessage = ValidateForm(form);
        if (!string.IsNullOrWhiteSpace(validationMessage)) return Failure(validationMessage);

        await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            var requestedItems = form.Items
                .Select(item => new
                {
                    ItemId = Normalize(item.ItemId),
                    item.QuantityAdded
                })
                .ToList();
            var itemIds = requestedItems.Select(item => item.ItemId).ToList();
            var inventoryItems = await _db.InventoryItems
                .Include(item => item.Equipment)
                .Where(item => itemIds.Contains(item.Id) && !item.IsDeleted)
                .ToListAsync();

            if (inventoryItems.Count != itemIds.Count)
            {
                await transaction.RollbackAsync();
                return Failure("One or more selected inventory items could not be found.");
            }

            var now = DateTime.UtcNow;
            var stockNumber = await GenerateNextStockNumberAsync(now.Year);
            var createdBy = string.IsNullOrWhiteSpace(userName) ? "System" : userName.Trim();
            var header = new StockInHeader
            {
                StockNumber = stockNumber,
                DeliveryDate = form.DeliveryDate.Date,
                Supplier = Normalize(form.Supplier),
                ReferenceNumber = Normalize(form.ReferenceNumber),
                Remarks = Normalize(form.Remarks),
                CreatedBy = createdBy,
                CreatedDate = now,
                LastUpdated = now,
                Status = StockInStatuses.Completed
            };

            _db.StockInHeaders.Add(header);
            await _db.SaveChangesAsync();

            var changedItemIds = new List<string>();

            foreach (var requestedItem in requestedItems)
            {
                var item = inventoryItems.Single(existing => existing.Id == requestedItem.ItemId);
                var newQuantity = checked(item.Quantity + requestedItem.QuantityAdded);
                item.Equipment!.SetTotalQuantityFromInventory(newQuantity);
                item.Quantity = newQuantity;
                item.UpdatedAt = now;

                _db.StockInItems.Add(new StockInItem
                {
                    StockInHeaderId = header.Id,
                    InventoryItemId = item.Id,
                    EquipmentId = item.EquipmentId,
                    EquipmentNameSnapshot = item.Equipment.EquipmentName,
                    Quantity = requestedItem.QuantityAdded,
                    BalanceAfter = newQuantity
                });

                _db.InventoryTransactions.Add(new InventoryTransaction
                {
                    InventoryItemId = item.Id,
                    ItemName = item.Equipment.EquipmentName,
                    Type = "Stock In",
                    Quantity = requestedItem.QuantityAdded,
                    TransactionDate = now,
                    UserName = createdBy,
                    ReferenceNumber = stockNumber,
                    Purpose = string.Empty,
                    IssuedTo = string.Empty,
                    Remarks = BuildHistoryRemarks(form),
                    BalanceAfter = newQuantity
                });

                changedItemIds.Add(item.Id);
            }

            await _db.SaveChangesAsync();
            await transaction.CommitAsync();

            var changedItems = LoadChangedItems(changedItemIds);
            return new StockInOperationResult(true, $"Stock In {stockNumber} saved successfully.", stockNumber, changedItems);
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync();
            return Failure("The inventory was changed by another user. Reload the page and try again.");
        }
        catch (OverflowException)
        {
            await transaction.RollbackAsync();
            return Failure("The resulting quantity is too large.");
        }
        catch (InvalidOperationException ex)
        {
            await transaction.RollbackAsync();
            return Failure(ex.Message);
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync();
            return Failure("The stock-in delivery could not be saved. Please try again.");
        }
    }

    public IReadOnlyList<StockInDeliverySummary> GetDeliveryHistory(int take = 8) => _db.StockInHeaders
        .AsNoTracking()
        .OrderByDescending(header => header.CreatedDate)
        .ThenByDescending(header => header.Id)
        .Take(take)
        .Select(header => new StockInDeliverySummary(
            header.Id,
            header.StockNumber,
            header.DeliveryDate,
            header.Supplier,
            header.Items.Count,
            header.Items.Sum(item => item.Quantity),
            header.Remarks,
            header.CreatedBy))
        .ToList();

    public StockInDeliveryDetails? GetDeliveryDetails(string stockNumber)
    {
        var normalizedStockNumber = Normalize(stockNumber);
        if (string.IsNullOrWhiteSpace(normalizedStockNumber)) return null;

        return _db.StockInHeaders
            .AsNoTracking()
            .Where(header => header.StockNumber == normalizedStockNumber)
            .Select(header => new StockInDeliveryDetails(
                header.StockNumber,
                header.DeliveryDate,
                header.Supplier,
                header.ReferenceNumber,
                header.Remarks,
                header.CreatedBy,
                header.Items
                    .OrderBy(item => item.EquipmentNameSnapshot)
                    .Select(item => new StockInDeliveryItemDetails(
                        item.EquipmentId,
                        item.EquipmentNameSnapshot,
                        item.Quantity,
                        item.BalanceAfter))
                    .ToList()))
            .FirstOrDefault();
    }

    private string ValidateForm(InventoryStockInForm form)
    {
        if (form.DeliveryDate == default) return "Delivery date is required.";
        if (form.Items.Count == 0) return "Add at least one equipment item before saving.";
        if (form.Items.Any(item => string.IsNullOrWhiteSpace(item.ItemId))) return "Select an inventory item for every row.";
        if (form.Items.Any(item => item.QuantityAdded < 1)) return "Quantity added must be at least 1.";

        var duplicateItem = form.Items
            .Select(item => Normalize(item.ItemId))
            .GroupBy(itemId => itemId, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(group => group.Count() > 1);
        return duplicateItem is null ? string.Empty : "Duplicate equipment rows are not allowed in the same delivery.";
    }

    private async Task<string> GenerateNextStockNumberAsync(int year)
    {
        var prefix = $"STK-{year}-";
        var stockNumbers = await _db.StockInHeaders
            .AsNoTracking()
            .Where(item => item.StockNumber.StartsWith(prefix))
            .Select(item => item.StockNumber)
            .ToListAsync();
        var next = stockNumbers
            .Select(stockNumber => int.TryParse(stockNumber[prefix.Length..], out var number) ? number : 0)
            .DefaultIfEmpty(0)
            .Max() + 1;

        var candidate = $"{prefix}{next:D6}";
        while (await _db.StockInHeaders.AnyAsync(item => item.StockNumber == candidate))
            candidate = $"{prefix}{++next:D6}";
        return candidate;
    }

    private IReadOnlyList<InventoryItem> LoadChangedItems(IEnumerable<string> itemIds) => _db.InventoryItems
        .AsNoTracking()
        .Include(item => item.Equipment)
        .Where(item => itemIds.Contains(item.Id))
        .OrderBy(item => item.Equipment!.EquipmentName)
        .ToList();

    private static string BuildHistoryRemarks(InventoryStockInForm form)
    {
        var remarks = Normalize(form.Remarks);
        return string.IsNullOrWhiteSpace(remarks) ? "Stock-in delivery received." : remarks;
    }

    private static StockInOperationResult Failure(string message) => new(false, message);
    private static string Normalize(string? value) => value?.Trim() ?? string.Empty;
}
