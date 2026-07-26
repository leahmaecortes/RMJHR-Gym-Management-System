using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using RJHMR_Gym_Management_System.Data;
using RJHMR_Gym_Management_System.Models;

namespace RJHMR_Gym_Management_System.Services;

public sealed class InventoryService : IInventoryService
{
    private readonly ApplicationDbContext _db;

    public InventoryService(ApplicationDbContext db) => _db = db;

    public IReadOnlyList<InventoryItem> GetActiveItems() => _db.InventoryItems
        .AsNoTracking()
        .Include(item => item.Equipment)
        .Where(item => !item.IsDeleted)
        .OrderBy(item => item.Equipment!.EquipmentName)
        .ToList();

    public IReadOnlyList<InventoryTransaction> GetTransactions() => _db.InventoryTransactions
        .AsNoTracking()
        .Include(item => item.InventoryItem)
            .ThenInclude(item => item!.Equipment)
        .OrderByDescending(item => item.TransactionDate)
        .ThenByDescending(item => item.Id)
        .ToList();

    public IReadOnlyList<Equipment> GetEquipmentOptions() => _db.Equipment
        .AsNoTracking()
        .Where(equipment => equipment.Status != "Archived" && equipment.Status != "Deleted")
        .Where(equipment => !_db.InventoryItems.Any(item => item.EquipmentId == equipment.EquipmentId && !item.IsDeleted))
        .OrderBy(item => item.EquipmentName)
        .ToList();

    public InventoryItem? GetById(string id)
    {
        var normalizedId = id?.Trim() ?? string.Empty;
        return string.IsNullOrWhiteSpace(normalizedId)
            ? null
            : _db.InventoryItems.AsNoTracking()
                .Include(item => item.Equipment)
                .SingleOrDefault(item => item.Id == normalizedId && !item.IsDeleted);
    }

    public bool HasActiveRecordForEquipment(string equipmentId)
    {
        var normalizedId = equipmentId?.Trim() ?? string.Empty;
        return !string.IsNullOrWhiteSpace(normalizedId) &&
            _db.InventoryItems.Any(item => item.EquipmentId == normalizedId && !item.IsDeleted);
    }

    public InventoryOperationResult Add(InventoryItemForm form, string? userName)
    {
        var equipmentId = form.EquipmentId?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(equipmentId)) return Failure("Select an existing equipment item.");
        if (form.Quantity < 0) return Failure("Quantity cannot be negative.");
        if (form.MinimumStockLevel < 0) return Failure("Stock level cannot be negative.");

        using var transaction = _db.Database.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            if (HasActiveRecordForEquipment(equipmentId))
                return Failure("This equipment already has an active inventory record.");

            var equipment = _db.Equipment.SingleOrDefault(item => item.EquipmentId == equipmentId);
            if (equipment is null) return Failure("Select an existing equipment item.");

            equipment.SetTotalQuantityFromInventory(form.Quantity);
            var item = new InventoryItem
            {
                Id = GenerateNextId(),
                EquipmentId = equipment.EquipmentId,
                Equipment = equipment,
                Quantity = form.Quantity,
                MinimumStockLevel = form.MinimumStockLevel,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            _db.InventoryItems.Add(item);
            AddTransaction(item, "Initial Stock", form.Quantity, form.Quantity,
                $"Initial stock entry for {equipment.EquipmentName}", userName);
            SaveAndCommit(transaction);
            return Success("Inventory item added successfully.", LoadForResponse(item.Id));
        }
        catch (DbUpdateConcurrencyException)
        {
            transaction.Rollback();
            return Failure("The equipment or inventory was changed by another user. Reload and try again.");
        }
        catch (InvalidOperationException ex)
        {
            transaction.Rollback();
            return Failure(ex.Message);
        }
        catch (DbUpdateException)
        {
            transaction.Rollback();
            if (HasActiveRecordForEquipment(equipmentId))
                return Failure("This equipment already has an active inventory record.");
            return Failure("The inventory item could not be saved. Please try again.");
        }
    }

    public InventoryOperationResult Update(InventoryEditForm form, string? userName)
    {
        if (string.IsNullOrWhiteSpace(form.Id)) return Failure("The selected inventory item was not found.");
        if (form.Quantity < 0) return Failure("Quantity cannot be negative.");

        using var transaction = _db.Database.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            var item = FindForUpdate(form.Id);
            if (item is null) return Failure("The selected inventory item was not found.");
            var previousQuantity = item.Quantity;
            SetInventoryQuantity(item, form.Quantity);
            item.Quantity = form.Quantity;
            item.UpdatedAt = DateTime.UtcNow;

            if (previousQuantity != form.Quantity)
                AddTransaction(item, "Inventory Edited", Math.Abs(form.Quantity - previousQuantity), form.Quantity, "Manual inventory quantity adjustment", userName);

            SaveAndCommit(transaction);
            return Success("Inventory item updated successfully.", LoadForResponse(item.Id));
        }
        catch (InvalidOperationException ex)
        {
            transaction.Rollback();
            return Failure(ex.Message);
        }
        catch (DbUpdateConcurrencyException)
        {
            transaction.Rollback();
            return Failure("This inventory item was changed by another user. Reload the page and try again.");
        }
        catch (DbUpdateException)
        {
            transaction.Rollback();
            return Failure("The inventory item could not be updated. Please try again.");
        }
    }

    public InventoryOperationResult Delete(string id)
    {
        using var transaction = _db.Database.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            var item = FindForUpdate(id);
            if (item is null) return Failure("The selected inventory item was not found.");

            item.Equipment!.SetTotalQuantityFromInventory(0);
            var transactions = _db.InventoryTransactions
                .Where(entry => entry.InventoryItemId == item.Id)
                .ToList();
            var stockInItems = _db.StockInItems
                .Where(entry => entry.InventoryItemId == item.Id)
                .ToList();
            var stockInHeaderIds = stockInItems
                .Select(entry => entry.StockInHeaderId)
                .Distinct()
                .ToList();
            var emptyStockInHeaderIds = stockInHeaderIds
                .Where(headerId => !_db.StockInItems.Any(entry =>
                    entry.StockInHeaderId == headerId && entry.InventoryItemId != item.Id))
                .ToList();
            var emptyStockInHeaders = _db.StockInHeaders
                .Where(header => emptyStockInHeaderIds.Contains(header.Id))
                .ToList();

            _db.InventoryTransactions.RemoveRange(transactions);
            _db.StockInItems.RemoveRange(stockInItems);
            _db.StockInHeaders.RemoveRange(emptyStockInHeaders);
            _db.InventoryItems.Remove(item);
            SaveAndCommit(transaction);
            return Success("Inventory record deleted successfully.");
        }
        catch (InvalidOperationException ex)
        {
            transaction.Rollback();
            return Failure(ex.Message);
        }
        catch (DbUpdateConcurrencyException)
        {
            transaction.Rollback();
            return Failure("This inventory item was changed by another user. Reload the page and try again.");
        }
        catch (DbUpdateException)
        {
            transaction.Rollback();
            return Failure("The inventory record could not be deleted. Please try again.");
        }
    }

    public InventoryOperationResult StockOut(InventoryStockOutForm form, string? userName)
    {
        if (form.QuantityRemoved < 1) return Failure("Quantity removed must be at least 1.");
        return ChangeQuantity(form.ItemId, -form.QuantityRemoved, "Stock Out", "Stock-out quantity issued.", userName, GenerateNextReference("STO", DateTime.UtcNow.Year));
    }

    public InventoryOperationResult Adjust(InventoryAdjustmentForm form, string? userName)
    {
        var adjustmentType = Normalize(form.AdjustmentType);
        if (adjustmentType is not ("Increase" or "Decrease" or "SetExactQuantity"))
            return Failure("Select a valid adjustment type.");
        if (form.AdjustmentQuantity < 0) return Failure("Adjustment quantity cannot be negative.");

        using var transaction = _db.Database.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            var item = FindForUpdate(form.ItemId);
            if (item is null) return Failure("The selected inventory item was not found.");
            var previousQuantity = item.Quantity;
            var newQuantity = adjustmentType switch
            {
                "Increase" => checked(previousQuantity + form.AdjustmentQuantity),
                "Decrease" => previousQuantity - form.AdjustmentQuantity,
                _ => form.AdjustmentQuantity
            };
            if (newQuantity < 0) return Failure("The adjustment cannot make quantity negative.");

            SetInventoryQuantity(item, newQuantity);
            item.Quantity = newQuantity;
            item.UpdatedAt = DateTime.UtcNow;
            var transactionType = adjustmentType switch
            {
                "Increase" => "Adjustment Increase",
                "Decrease" => "Adjustment Decrease",
                _ => "Exact Quantity Adjustment"
            };
            AddTransaction(item, transactionType, Math.Abs(newQuantity - previousQuantity), newQuantity,
                adjustmentType == "SetExactQuantity" ? "Exact quantity adjustment." : $"Quantity adjustment: {adjustmentType}.", userName);
            SaveAndCommit(transaction);
            return Success("Inventory adjusted successfully.", LoadForResponse(item.Id));
        }
        catch (InvalidOperationException ex)
        {
            transaction.Rollback();
            return Failure(ex.Message);
        }
        catch (OverflowException)
        {
            transaction.Rollback();
            return Failure("The resulting quantity is too large.");
        }
        catch (DbUpdateConcurrencyException)
        {
            transaction.Rollback();
            return Failure("This inventory item was changed by another user. Reload the page and try again.");
        }
        catch (DbUpdateException)
        {
            transaction.Rollback();
            return Failure("The inventory adjustment could not be saved. Please try again.");
        }
    }

    private InventoryOperationResult ChangeQuantity(
        string itemId,
        int delta,
        string type,
        string? remarks,
        string? userName,
        string? referenceNumber = null)
    {
        using var transaction = _db.Database.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            var item = FindForUpdate(itemId);
            if (item is null) return Failure("The selected inventory item was not found.");
            var availableQuantity = Math.Min(item.Quantity, item.Equipment!.AvailableQuantity);
            if (delta < 0 && -delta > availableQuantity)
                return Failure("Stock out cannot exceed the available quantity.");

            var newQuantity = checked(item.Quantity + delta);
            if (newQuantity < 0) return Failure("Quantity cannot be negative.");
            SetInventoryQuantity(item, newQuantity);
            item.Quantity = newQuantity;
            item.UpdatedAt = DateTime.UtcNow;
            AddTransaction(item, type, Math.Abs(delta), newQuantity, remarks, userName, referenceNumber);
            SaveAndCommit(transaction);
            return Success($"{type} recorded successfully.", LoadForResponse(item.Id));
        }
        catch (InvalidOperationException ex)
        {
            transaction.Rollback();
            return Failure(ex.Message);
        }
        catch (OverflowException)
        {
            transaction.Rollback();
            return Failure("The resulting quantity is too large.");
        }
        catch (DbUpdateConcurrencyException)
        {
            transaction.Rollback();
            return Failure("This inventory item was changed by another user. Reload the page and try again.");
        }
        catch (DbUpdateException)
        {
            transaction.Rollback();
            return Failure("The inventory movement could not be saved. Please try again.");
        }
    }

    private InventoryItem? FindForUpdate(string id)
    {
        var normalizedId = id?.Trim() ?? string.Empty;
        return _db.InventoryItems
            .Include(item => item.Equipment)
            .SingleOrDefault(item => item.Id == normalizedId && !item.IsDeleted);
    }

    private void SetInventoryQuantity(InventoryItem item, int quantity)
    {
        if (quantity < 0) throw new InvalidOperationException("Quantity cannot be negative.");
        item.Equipment!.SetTotalQuantityFromInventory(quantity);
    }

    private void AddTransaction(
        InventoryItem item,
        string type,
        int quantity,
        int balanceAfter,
        string? remarks,
        string? userName,
        string? referenceNumber = null)
    {
        _db.InventoryTransactions.Add(new InventoryTransaction
        {
            InventoryItemId = item.Id,
            ItemName = item.Equipment?.EquipmentName ?? item.ItemName,
            Type = type,
            Quantity = Math.Max(0, quantity),
            TransactionDate = DateTime.UtcNow,
            UserName = string.IsNullOrWhiteSpace(userName) ? "System" : userName.Trim(),
            ReferenceNumber = Normalize(referenceNumber),
            Purpose = string.Empty,
            IssuedTo = string.Empty,
            Remarks = Normalize(remarks),
            BalanceAfter = balanceAfter
        });
    }

    private InventoryItem? LoadForResponse(string id) => GetById(id);

    private void SaveAndCommit(IDbContextTransaction transaction)
    {
        _db.SaveChanges();
        transaction.Commit();
    }

    private string GenerateNextId()
    {
        var next = _db.InventoryItems.AsNoTracking().Select(item => item.Id).AsEnumerable()
            .Select(item => item.StartsWith("INV-", StringComparison.OrdinalIgnoreCase) && int.TryParse(item[4..], out var number) ? number : 0)
            .DefaultIfEmpty(0).Max() + 1;
        var candidate = $"INV-{next:D3}";
        while (_db.InventoryItems.Any(item => item.Id == candidate)) candidate = $"INV-{++next:D3}";
        return candidate;
    }

    private string GenerateNextReference(string code, int year)
    {
        var prefix = $"{code}-{year}-";
        var next = _db.InventoryTransactions.AsNoTracking()
            .Where(item => item.ReferenceNumber.StartsWith(prefix))
            .Select(item => item.ReferenceNumber)
            .AsEnumerable()
            .Select(reference => int.TryParse(reference[prefix.Length..], out var number) ? number : 0)
            .DefaultIfEmpty(0)
            .Max() + 1;

        var candidate = $"{prefix}{next:D6}";
        while (_db.InventoryTransactions.Any(item => item.ReferenceNumber == candidate))
            candidate = $"{prefix}{++next:D6}";
        return candidate;
    }

    private static InventoryOperationResult Success(string message, InventoryItem? item = null) => new(true, message, item);
    private static InventoryOperationResult Failure(string message) => new(false, message);
    private static string Normalize(string? value) => value?.Trim() ?? string.Empty;
}
