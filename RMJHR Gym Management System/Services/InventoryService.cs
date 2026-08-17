using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using RMJHR_Gym_Management_System.Data;
using RMJHR_Gym_Management_System.Models;

namespace RMJHR_Gym_Management_System.Services;

public sealed class InventoryService : IInventoryService
{
    private const string StockInTransactionType = "Stock In";
    private const string StockOutTransactionType = "Stock Out";
    private readonly ApplicationDbContext _db;
    private readonly IAdministratorPinService _administratorPinService;
    private readonly IAppDateTimeProvider _clock;

    public InventoryService(ApplicationDbContext db, IAdministratorPinService administratorPinService, IAppDateTimeProvider clock)
    {
        _db = db;
        _administratorPinService = administratorPinService;
        _clock = clock;
    }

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

    public IReadOnlyList<AdjustmentStockNumberOption> GetAdjustmentStockNumbers()
    {
        var stockInOptions = _db.StockInHeaders
            .AsNoTracking()
            .Where(header => header.Status != StockInStatuses.Voided)
            .OrderByDescending(header => header.DeliveryDate)
            .ThenByDescending(header => header.Id)
            .Select(header => new
            {
                StockNumber = header.StockNumber,
                TransactionType = StockInTransactionType,
                TransactionDate = header.DeliveryDate,
                Items = header.Items
                    .Where(item => item.InventoryItem != null && !item.InventoryItem.IsDeleted)
                    .Select(item => new AdjustmentStockItemOption(
                        item.InventoryItemId,
                        item.EquipmentId,
                        item.EquipmentNameSnapshot,
                        item.Equipment == null ? string.Empty : item.Equipment.Description ?? string.Empty,
                        item.InventoryItem == null ? 0 : item.InventoryItem.Quantity))
                    .ToList()
            })
            .ToList()
            .Where(item => item.Items.Count > 0)
            .Select(item => new AdjustmentStockNumberOption(item.StockNumber, item.TransactionType, item.TransactionDate, item.Items))
            .ToList();

        var stockOutRows = _db.InventoryTransactions
            .AsNoTracking()
            .Include(item => item.InventoryItem)
                .ThenInclude(item => item!.Equipment)
            .Where(item => !item.IsVoided && item.Type == StockOutTransactionType && item.ReferenceNumber != string.Empty && item.InventoryItem != null && !item.InventoryItem.IsDeleted)
            .OrderByDescending(item => item.TransactionDate)
            .ThenByDescending(item => item.Id)
            .Select(item => new
            {
                item.ReferenceNumber,
                item.TransactionDate,
                item.InventoryItemId,
                EquipmentId = item.InventoryItem == null ? string.Empty : item.InventoryItem.EquipmentId,
                item.ItemName,
                Description = item.InventoryItem == null || item.InventoryItem.Equipment == null ? string.Empty : item.InventoryItem.Equipment.Description,
                CurrentQuantity = item.InventoryItem == null ? 0 : item.InventoryItem.Quantity
            })
            .ToList()
            .GroupBy(item => item.ReferenceNumber, StringComparer.OrdinalIgnoreCase)
            .Select(group => new AdjustmentStockNumberOption(
                group.Key,
                StockOutTransactionType,
                group.Max(item => item.TransactionDate),
                group.GroupBy(item => item.InventoryItemId, StringComparer.OrdinalIgnoreCase)
                    .Select(itemGroup => itemGroup.OrderByDescending(item => item.TransactionDate).First())
                    .Select(item => new AdjustmentStockItemOption(
                        item.InventoryItemId,
                        item.EquipmentId,
                        item.ItemName,
                        item.Description ?? string.Empty,
                        item.CurrentQuantity))
                    .ToList()))
            .ToList();

        return stockInOptions
            .Concat(stockOutRows)
            .GroupBy(item => item.StockNumber, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.OrderByDescending(item => item.TransactionDate).First())
            .OrderByDescending(item => item.TransactionDate)
            .ToList();
    }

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
                CreatedAt = _clock.Now,
                UpdatedAt = _clock.Now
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
            item.UpdatedAt = _clock.Now;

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
        return ChangeQuantity(form.ItemId, -form.QuantityRemoved, "Stock Out", "Stock-out quantity issued.", userName, GenerateNextReference("STO", _clock.Now.Year));
    }

    public InventoryOperationResult Adjust(InventoryAdjustmentForm form, AdjustmentAuthorizationContext authorization)
    {
        var adjustmentType = Normalize(form.AdjustmentType);
        var stockNumber = Normalize(form.StockNumber);
        if (string.IsNullOrWhiteSpace(stockNumber)) return Failure("Select a stock number.");
        if (adjustmentType is not ("Increase" or "Decrease" or "SetExactQuantity"))
            return Failure("Select a valid adjustment type.");
        if (form.AdjustmentQuantity < 0) return Failure("Adjustment quantity cannot be negative.");
        if (adjustmentType is ("Increase" or "Decrease") && form.AdjustmentQuantity < 1)
            return Failure("Adjustment quantity must be at least 1.");

        using var transaction = _db.Database.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            var authorizationResult = VerifyAdjustmentAuthorization(authorization);
            if (!authorizationResult.Success) return Failure(authorizationResult.Message);

            if (!StockNumberContainsInventoryItem(stockNumber, form.ItemId))
                return Failure("The selected equipment item does not belong to the selected stock number.");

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
            item.UpdatedAt = _clock.Now;
            var transactionType = adjustmentType switch
            {
                "Increase" => "Adjustment Increase",
                "Decrease" => "Adjustment Decrease",
                _ => "Exact Quantity Adjustment"
            };
            AddTransaction(item, transactionType, Math.Abs(newQuantity - previousQuantity), newQuantity,
                BuildAdjustmentRemarks(adjustmentType, previousQuantity, newQuantity, authorizationResult.AuthorisedBy, authorization.RequiresAdministratorPin), authorization.InitiatedBy, stockNumber);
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

    public AdministratorPinResult AuthorizeAdjustment(AdjustmentAuthorizationContext authorization) =>
        VerifyAdjustmentAuthorization(authorization);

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
            item.UpdatedAt = _clock.Now;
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

    private bool StockNumberContainsInventoryItem(string stockNumber, string inventoryItemId)
    {
        var normalizedStockNumber = Normalize(stockNumber);
        var normalizedItemId = Normalize(inventoryItemId);
        if (string.IsNullOrWhiteSpace(normalizedStockNumber) || string.IsNullOrWhiteSpace(normalizedItemId)) return false;

        var stockInMatch = _db.StockInHeaders
            .Any(header => header.StockNumber == normalizedStockNumber &&
                header.Status != StockInStatuses.Voided &&
                header.Items.Any(item => item.InventoryItemId == normalizedItemId));
        if (stockInMatch) return true;

        return _db.InventoryTransactions.Any(item =>
            !item.IsVoided &&
            item.Type == StockOutTransactionType &&
            item.ReferenceNumber == normalizedStockNumber &&
            item.InventoryItemId == normalizedItemId);
    }

    private AdministratorPinResult VerifyAdjustmentAuthorization(AdjustmentAuthorizationContext authorization)
    {
        if (string.IsNullOrWhiteSpace(authorization.InitiatedBy))
            return new(false, "You must be signed in to adjust stock.", string.Empty);

        if (authorization.IsAdministrator)
            return new(true, string.Empty, authorization.InitiatedBy);

        if (!authorization.RequiresAdministratorPin)
            return new(false, "You are not authorised to adjust stock.", string.Empty);

        if (string.IsNullOrWhiteSpace(authorization.AdministratorPin))
            return new(false, "Admin PIN is required for Employee stock adjustments.", string.Empty);

        var pinResult = _administratorPinService.VerifyAdministratorPin(authorization.AdministratorPin ?? string.Empty);
        return pinResult.Success
            ? pinResult
            : new AdministratorPinResult(false, "Invalid Admin PIN. Stock adjustment was not authorized.");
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
            TransactionDate = _clock.Now,
            UserName = StaffDisplayName.ForInventoryAuditValue(userName),
            ReferenceNumber = Normalize(referenceNumber),
            Purpose = string.Empty,
            IssuedTo = string.Empty,
            Remarks = Normalize(remarks),
            BalanceAfter = balanceAfter
        });
    }

    private static string BuildAdjustmentRemarks(string adjustmentType, int previousQuantity, int newQuantity, string authorisedBy, bool usedAdministratorPin)
    {
        var label = adjustmentType == "SetExactQuantity" ? "Set exact quantity" : $"{adjustmentType} quantity";
        return usedAdministratorPin
            ? $"{label}. Previous quantity: {previousQuantity}. New quantity: {newQuantity}. Authorization: Admin PIN. Authorised by: {StaffDisplayName.ForAuditValue(authorisedBy)}."
            : $"{label}. Previous quantity: {previousQuantity}. New quantity: {newQuantity}. Authorization: Admin Role.";
    }

    private sealed record AdjustmentPinVerificationResult(bool Success, string Message, string AuthorisedBy);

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
