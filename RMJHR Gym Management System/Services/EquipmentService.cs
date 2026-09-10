using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using RMJHR_Gym_Management_System.Data;
using RMJHR_Gym_Management_System.Models;

namespace RMJHR_Gym_Management_System.Services;

// Handles equipment, category, inventory, and repair operations
public sealed class EquipmentService : IEquipmentService
{
    // Database connection
    private readonly ApplicationDbContext _db;
    // Provides current application date and time
    private readonly IAppDateTimeProvider _clock;

    // Initializes equipment service
    public EquipmentService(ApplicationDbContext db, IAppDateTimeProvider clock)
    {
        _db = db;
        _clock = clock;
    }

    // Gets equipment list and inventory summary data
    public EquipmentManagementData GetEquipmentManagementData(string? searchTerm = null)
    {
        // Loads equipment with category information
        var query = _db.Equipment
            .Include(item => item.Category)
            .AsNoTracking();

        // Gets all equipment before filtering
        var all = query.ToList();

        var normalizedSearch = searchTerm?.Trim();
        // Filters equipment using search text
        if (!string.IsNullOrWhiteSpace(normalizedSearch))
        {
            query = query.Where(item =>
                item.EquipmentId.Contains(normalizedSearch) ||
                item.EquipmentName.Contains(normalizedSearch) ||
                (item.Description ?? string.Empty).Contains(normalizedSearch) ||
                item.Category.CategoryName.Contains(normalizedSearch));
        }

        var items = query.ToList();
        // Returns equipment list with quantity summaries
        return new EquipmentManagementData(
            items.OrderByDescending(item => EquipmentNumber(item.EquipmentId)).ThenBy(item => item.EquipmentName).Select(item => CloneEquipment(item)).ToList(),
            all.Count,
            all.Sum(item => item.TotalQuantity),
            all.Sum(item => item.AvailableQuantity),
            all.Sum(item => item.UnderRepairQuantity),
            all.Sum(item => item.DamagedQuantity),
            all.Sum(item => item.BrokenQuantity));
    }

    // Gets active equipment categories only
    public IReadOnlyList<EquipmentCategory> GetActiveCategories() => _db.EquipmentCategories
        .AsNoTracking()
        .Where(category => category.IsActive && !category.IsDeleted)
        .OrderBy(category => category.CategoryName)
        .ToList();

    // Gets category list with equipment count
    public IReadOnlyList<EquipmentCategorySummary> GetCategories() => _db.EquipmentCategories
        .AsNoTracking()
        .Where(category => category.IsActive && !category.IsDeleted)
        .OrderBy(category => category.CategoryName)
        .Select(category => new EquipmentCategorySummary(
            category.CategoryId,
            category.CategoryName,
            category.Equipment.Count))
        .ToList();

    // Adds a new equipment category
    public EquipmentCategoryOperationResult AddCategory(string name)
    {
        // Removes extra spaces from category name
        var normalizedName = name?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(normalizedName)) return CategoryFailure("Category name is required.");

        try
        {
            // Prevents duplicate category names
            if (_db.EquipmentCategories.Any(category => category.CategoryName == normalizedName))
                return CategoryFailure("A category with this name already exists.");

            // Creates new category record
            var category = new EquipmentCategory
            {
                CategoryName = normalizedName,
                IsActive = true
            };

            _db.EquipmentCategories.Add(category);
            _db.SaveChanges();
            return CategorySuccess("Category added successfully.", CloneCategory(category));
        }
        catch (DbUpdateException)
        {
            // Handles database saving errors
            return CategoryFailure("The category could not be added. Please try again.");
        }
    }

    // Updates an existing equipment category
    public EquipmentCategoryOperationResult UpdateCategory(int id, string name)
    {
        // Removes extra spaces from category name
        var normalizedName = name?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(normalizedName)) return CategoryFailure("Category name is required.");

        try
        {
            // Finds the active category to update
            var category = _db.EquipmentCategories.SingleOrDefault(item => item.CategoryId == id && item.IsActive && !item.IsDeleted);
            if (category is null) return CategoryFailure("The selected category was not found.");
            // Prevents duplicate category names
            if (_db.EquipmentCategories.Any(item => item.CategoryId != id && item.CategoryName == normalizedName))
                return CategoryFailure("A category with this name already exists.");

            // Updates category name
            category.CategoryName = normalizedName;
            _db.SaveChanges();
            return CategorySuccess("Category updated successfully.", CloneCategory(category));
        }
        catch (DbUpdateConcurrencyException)
        {
            // Handles changes made by another user
            return CategoryFailure("This category was changed by another user. Reload the page and try again.");
        }
        catch (DbUpdateException)
        {
            // Handles database update errors
            return CategoryFailure("The category could not be updated. Please try again.");
        }
    }

    // Deletes an equipment category
    public EquipmentCategoryOperationResult DeleteCategory(int id)
    {
        try
        {
            // Finds the selected category
            var category = _db.EquipmentCategories.SingleOrDefault(item => item.CategoryId == id && item.IsActive && !item.IsDeleted);
            if (category is null) return CategoryFailure("The selected category was not found.");
            // Prevents deleting categories still assigned to equipment
            if (_db.Equipment.Any(item => item.CategoryId == id))
                return CategoryFailure("This category is currently assigned to equipment and cannot be deleted.");

            _db.EquipmentCategories.Remove(category);
            _db.SaveChanges();
            return CategorySuccess("Category deleted successfully.", CloneCategory(category));
        }
        catch (DbUpdateConcurrencyException)
        {
            // Handles category changes from another user
            return CategoryFailure("This category was changed by another user. Reload the page and try again.");
        }
        catch (DbUpdateException)
        {
            // Handles delete database errors
            return CategoryFailure("The category could not be deleted. Please try again.");
        }
    }

    // Gets equipment details by ID
    public Equipment? GetById(string id, bool includeHistory = false)
    {
        // Cleans the equipment ID
        var normalizedId = id?.Trim() ?? string.Empty;
        // Loads equipment with category information
        var query = _db.Equipment.Include(item => item.Category).AsNoTracking();
        // Includes repair history when requested
        if (includeHistory)
        {
            query = query.Include(item => item.RepairHistory)
                .ThenInclude(item => item.CreatedByUser);
        }

        var equipment = query.SingleOrDefault(item => item.EquipmentId == normalizedId);
        if (equipment is null) return null;

        // Copies repair history data if available
        var history = includeHistory
            ? equipment.RepairHistory.OrderBy(item => item.CreatedDate).Select(CloneHistory).ToList()
            : null;

        return CloneEquipment(equipment, history);
    }

    // Gets repair history for selected equipment
    public IReadOnlyList<EquipmentRepairHistory> GetRepairHistory(string equipmentId)
    {
        // Cleans equipment ID
        var normalizedId = equipmentId?.Trim() ?? string.Empty;
        return _db.EquipmentRepairHistory
            .AsNoTracking()
            .Include(history => history.CreatedByUser)
            .Where(history => history.EquipmentId == normalizedId)
            .OrderBy(history => history.CreatedDate)
            .ToList()
            .Select(CloneHistory)
            .ToList();
    }

    public bool NameExists(string name, string? excludingId = null)
    {
        var normalizedName = name?.Trim() ?? string.Empty;
        var normalizedId = excludingId?.Trim();
        return _db.Equipment.Any(item => item.EquipmentName == normalizedName &&
            (normalizedId == null || item.EquipmentId != normalizedId));
    }

    public bool EquipmentExists(string name, string? description, int categoryId, string? excludingId = null)
    {
        var normalizedName = Normalize(name);
        var normalizedDescription = NormalizeOptionalDescription(description) ?? string.Empty;
        var normalizedId = excludingId?.Trim();
        var comparisonName = normalizedName.ToUpperInvariant();
        var comparisonDescription = normalizedDescription.ToUpperInvariant();
        return _db.Equipment.Any(item =>
            item.CategoryId == categoryId &&
            item.EquipmentName.ToUpper() == comparisonName &&
            (item.Description ?? string.Empty).ToUpper() == comparisonDescription &&
            (normalizedId == null || item.EquipmentId != normalizedId));
    }

    public EquipmentOperationResult Add(string name, string? description, int categoryId, string? createdBy = null, int? createdByUserId = null)
    {
        var normalizedName = Normalize(name);
        var normalizedDescription = NormalizeOptionalDescription(description);
        if (string.IsNullOrWhiteSpace(normalizedName)) return Failure("Equipment Name is required.");
        if (normalizedDescription?.Length > 200) return Failure("Description cannot exceed 200 characters.");
        if (categoryId <= 0) return Failure("Please select an active equipment category.");

        using var transaction = _db.Database.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            // ID values are derived from the current maximum for the required
            // EQP-### display format. Serialize that short critical section so
            // concurrent web requests cannot select the same next number or
            // deadlock while holding range locks.
            _db.Database.ExecuteSqlRaw(@"
DECLARE @lockResult int;
EXEC @lockResult = sys.sp_getapplock
    @Resource = N'RMJHR.EquipmentIdGeneration',
    @LockMode = N'Exclusive',
    @LockOwner = N'Transaction',
    @LockTimeout = 10000;
IF @lockResult < 0 THROW 51000, 'Equipment ID generation is busy.', 1;");

            var category = FindAvailableCategory(categoryId);
            if (category is null) return Failure("Please select an active equipment category.");
            if (EquipmentExists(normalizedName, normalizedDescription, categoryId))
                return Failure("An equipment item with this name, description, and category already exists.");

            var equipment = new Equipment
            {
                EquipmentId = GenerateNextId(),
                EquipmentName = normalizedName,
                Description = normalizedDescription,
                CategoryId = categoryId,
                Category = category
            };
            equipment.InitializeInventory(0);

            _db.Equipment.Add(equipment);
            EnsureInventoryRecord(equipment, createdBy, createdByUserId);
            _db.SaveChanges();
            transaction.Commit();
            return Success("Equipment added successfully.", CloneEquipment(equipment));
        }
        catch (DbUpdateException)
        {
            transaction.Rollback();
            return Failure("The equipment could not be added. Please try again.");
        }
        catch (SqlException)
        {
            transaction.Rollback();
            return Failure("The equipment could not be added because ID generation is busy. Please try again.");
        }
    }

    public EquipmentOperationResult Update(string id, string name, string? description, int categoryId, int totalQuantity)
    {
        var normalizedId = id?.Trim() ?? string.Empty;
        var normalizedName = Normalize(name);
        var normalizedDescription = NormalizeOptionalDescription(description);
        if (string.IsNullOrWhiteSpace(normalizedName)) return Failure("Equipment Name is required.");
        if (normalizedDescription?.Length > 200) return Failure("Description cannot exceed 200 characters.");
        if (categoryId <= 0) return Failure("Please select an active equipment category.");

        using var transaction = _db.Database.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            var category = FindAvailableCategory(categoryId);
            if (category is null) return Failure("Please select an active equipment category.");
            var equipment = FindForUpdate(normalizedId);
            if (equipment is null) return Failure("The selected equipment was not found.");
            if (EquipmentExists(normalizedName, normalizedDescription, categoryId, normalizedId))
                return Failure("An equipment item with this name, description, and category already exists.");

            equipment.EquipmentName = normalizedName;
            equipment.Description = normalizedDescription;
            equipment.CategoryId = categoryId;
            equipment.Category = category;
            equipment.SetTotalQuantityFromInventory(totalQuantity);
            SaveAndCommit(transaction);
            return Success("Equipment updated successfully.", CloneEquipment(equipment));
        }
        catch (ArgumentOutOfRangeException ex)
        {
            transaction.Rollback();
            return Failure(ex.Message);
        }
        catch (InvalidOperationException ex)
        {
            transaction.Rollback();
            return Failure(ex.Message);
        }
        catch (DbUpdateConcurrencyException)
        {
            transaction.Rollback();
            return Failure("This equipment was changed by another user. Reload the page and try again.");
        }
    }

    public EquipmentOperationResult Delete(string id)
    {
        var normalizedId = id?.Trim() ?? string.Empty;
        using var transaction = _db.Database.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            var equipment = FindForUpdate(normalizedId);
            if (equipment is null) return Failure("The selected equipment was not found.");

            var inventoryItems = _db.InventoryItems
                .Where(item => item.EquipmentId == normalizedId)
                .ToList();
            var inventoryIds = inventoryItems.Select(item => item.Id).ToList();
            var movementHistory = _db.InventoryTransactions
                .Where(entry => inventoryIds.Contains(entry.InventoryItemId))
                .ToList();
            var stockInItems = _db.StockInItems
                .Where(entry => entry.EquipmentId == normalizedId || inventoryIds.Contains(entry.InventoryItemId))
                .ToList();
            var stockInHeaderIds = stockInItems
                .Select(entry => entry.StockInHeaderId)
                .Distinct()
                .ToList();
            var stockInInventoryIds = stockInItems
                .Select(entry => entry.InventoryItemId)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var emptyStockInHeaderIds = stockInHeaderIds
                .Where(headerId => !_db.StockInItems.Any(entry =>
                    entry.StockInHeaderId == headerId &&
                    entry.EquipmentId != normalizedId &&
                    !stockInInventoryIds.Contains(entry.InventoryItemId)))
                .ToList();
            var emptyStockInHeaders = _db.StockInHeaders
                .Where(header => emptyStockInHeaderIds.Contains(header.Id))
                .ToList();
            var repairHistory = _db.EquipmentRepairHistory
                .Where(entry => entry.EquipmentId == normalizedId)
                .ToList();

            _db.InventoryTransactions.RemoveRange(movementHistory);
            _db.StockInItems.RemoveRange(stockInItems);
            _db.StockInHeaders.RemoveRange(emptyStockInHeaders);
            _db.InventoryItems.RemoveRange(inventoryItems);
            _db.EquipmentRepairHistory.RemoveRange(repairHistory);
            _db.Equipment.Remove(equipment);
            SaveAndCommit(transaction);
            return Success("Equipment deleted successfully.");
        }
        catch (DbUpdateConcurrencyException)
        {
            transaction.Rollback();
            return Failure("This equipment was changed by another user. Reload the page and try again.");
        }
        catch (DbUpdateException)
        {
            transaction.Rollback();
            return Failure("The equipment and its related records could not be deleted. Please try again.");
        }
    }

    public EquipmentOperationResult SetTotalFromInventory(string id, int totalQuantity)
    {
        var normalizedId = id?.Trim() ?? string.Empty;
        using var transaction = _db.Database.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            var equipment = FindForUpdate(normalizedId);
            if (equipment is null) return Failure("The selected equipment was not found.");

            equipment.SetTotalQuantityFromInventory(totalQuantity);
            SaveAndCommit(transaction);
            return Success("Inventory total updated.", CloneEquipment(equipment));
        }
        catch (ArgumentOutOfRangeException ex)
        {
            transaction.Rollback();
            return Failure(ex.Message);
        }
        catch (InvalidOperationException ex)
        {
            transaction.Rollback();
            return Failure(ex.Message);
        }
        catch (DbUpdateConcurrencyException)
        {
            transaction.Rollback();
            return Failure("This equipment was changed by another user. Reload the page and try again.");
        }
    }

    public EquipmentOperationResult SendToRepair(string id, int quantity, string? remarks = null, string? createdBy = null, int? createdByUserId = null) =>
        ExecuteConditionOperation(
            id,
            quantity,
            EquipmentRepairActionTypes.SentToRepair,
            _ => EquipmentStatuses.Damaged,
            EquipmentStatuses.UnderRepair,
            remarks,
            createdBy,
            createdByUserId,
            equipment => equipment.DamagedQuantity == 0
                ? "This equipment must first be marked as Damaged before it can be sent for repair."
                : equipment.DamagedQuantity >= quantity
                ? null
                : "Quantity cannot exceed the Damaged Quantity.",
            equipment =>
            {
                equipment.DamagedQuantity -= quantity;
                equipment.UnderRepairQuantity += quantity;
            },
            "Equipment sent to repair.");

    public EquipmentOperationResult MarkAsRepaired(string id, int quantity, string? remarks = null, string? createdBy = null, int? createdByUserId = null) =>
        ExecuteConditionOperation(
            id,
            quantity,
            EquipmentRepairActionTypes.Repaired,
            _ => EquipmentStatuses.UnderRepair,
            EquipmentStatuses.Active,
            remarks,
            createdBy,
            createdByUserId,
            equipment => equipment.UnderRepairQuantity >= quantity
                ? null
                : "Quantity cannot exceed the Under Repair Quantity.",
            equipment =>
            {
                equipment.UnderRepairQuantity -= quantity;
                equipment.AvailableQuantity += quantity;
            },
            "Equipment marked as repaired.");

    public EquipmentOperationResult MarkAsDamaged(string id, int quantity, string? remarks = null, string? createdBy = null, int? createdByUserId = null) =>
        ExecuteConditionOperation(
            id,
            quantity,
            EquipmentRepairActionTypes.Damaged,
            _ => EquipmentStatuses.Active,
            EquipmentStatuses.Damaged,
            remarks,
            createdBy,
            createdByUserId,
            equipment => equipment.AvailableQuantity >= quantity
                ? null
                : "Quantity cannot exceed the Available Quantity.",
            equipment =>
            {
                equipment.AvailableQuantity -= quantity;
                equipment.DamagedQuantity += quantity;
            },
            "Equipment marked as damaged.");

    public EquipmentOperationResult MarkAsBroken(string id, int quantity, string? remarks = null, string? createdBy = null, int? createdByUserId = null) =>
        ExecuteConditionOperation(
            id,
            quantity,
            EquipmentRepairActionTypes.Broken,
            equipment => equipment.UnderRepairQuantity > 0 ? EquipmentStatuses.UnderRepair : EquipmentStatuses.Damaged,
            EquipmentStatuses.Broken,
            remarks,
            createdBy,
            createdByUserId,
            equipment => BrokenSourceQuantity(equipment) == 0
                ? "Only damaged or under repair equipment can be marked as broken."
                : BrokenSourceQuantity(equipment) >= quantity
                ? null
                : $"The quantity to mark as broken cannot exceed the {BrokenSourceLabel(equipment)} quantity.",
            equipment =>
            {
                if (equipment.UnderRepairQuantity > 0)
                {
                    equipment.UnderRepairQuantity -= quantity;
                }
                else
                {
                    equipment.DamagedQuantity -= quantity;
                }

                equipment.TotalQuantity -= quantity;
                equipment.BrokenQuantity += quantity;
                SyncInventoryQuantity(equipment);
            },
            "Equipment marked as broken.",
            (equipment, brokenQuantity, actor, actorId) => AddBrokenStockOutTransaction(equipment, brokenQuantity, actor, actorId));

    private EquipmentOperationResult ExecuteConditionOperation(
        string id,
        int quantity,
        string actionType,
        Func<Equipment, string> previousStatus,
        string newStatus,
        string? remarks,
        string? createdBy,
        int? createdByUserId,
        Func<Equipment, string?> validate,
        Action<Equipment> update,
        string successMessage,
        Action<Equipment, int, string?, int?>? afterUpdate = null)
    {
        if (quantity <= 0) return Failure("Quantity must be greater than zero.");

        var normalizedId = id?.Trim() ?? string.Empty;
        using var transaction = _db.Database.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            var equipment = FindForUpdate(normalizedId);
            if (equipment is null) return Failure("The selected equipment was not found.");

            var validationError = validate(equipment);
            if (validationError is not null) return Failure(validationError);

            var recordedPreviousStatus = previousStatus(equipment);
            update(equipment);
            afterUpdate?.Invoke(equipment, quantity, createdBy, createdByUserId);
            equipment.UpdateStatusFromInventory();
            if (!equipment.HasValidInventoryTotals) return Failure("The quantity balance would become inconsistent.");

            _db.EquipmentRepairHistory.Add(new EquipmentRepairHistory
            {
                EquipmentId = equipment.EquipmentId,
                EquipmentNameSnapshot = equipment.EquipmentName,
                ActionType = actionType,
                Quantity = quantity,
                PreviousStatus = recordedPreviousStatus,
                NewStatus = newStatus,
                Remarks = remarks?.Trim() ?? string.Empty,
                CreatedBy = EquipmentAuditRole(createdBy, createdByUserId),
                CreatedByUserId = createdByUserId,
                CreatedDate = _clock.Now
            });

            SaveAndCommit(transaction);
            return Success(successMessage, CloneEquipment(equipment));
        }
        catch (DbUpdateConcurrencyException)
        {
            transaction.Rollback();
            return Failure("This equipment was changed by another user. Reload the page and try again.");
        }
        catch (DbUpdateException)
        {
            transaction.Rollback();
            return Failure("The equipment status could not be saved. Please try again.");
        }
    }

    private Equipment? FindForUpdate(string id) => _db.Equipment.Include(item => item.Category).SingleOrDefault(item => item.EquipmentId == id);
    private static int BrokenSourceQuantity(Equipment equipment) => equipment.UnderRepairQuantity > 0
        ? equipment.UnderRepairQuantity
        : equipment.DamagedQuantity;

    private static string BrokenSourceLabel(Equipment equipment) => equipment.UnderRepairQuantity > 0
        ? "under repair"
        : "damaged";

    private EquipmentCategory? FindAvailableCategory(int categoryId) => _db.EquipmentCategories
        .SingleOrDefault(category => category.CategoryId == categoryId && category.IsActive && !category.IsDeleted);

    private void SaveAndCommit(IDbContextTransaction transaction)
    {
        _db.SaveChanges();
        transaction.Commit();
    }

    private void EnsureInventoryRecord(Equipment equipment, string? createdBy = null, int? createdByUserId = null)
    {
        var existingInventory = _db.InventoryItems.SingleOrDefault(item => item.EquipmentId == equipment.EquipmentId);
        if (existingInventory is not null)
        {
            if (existingInventory.IsDeleted)
            {
                existingInventory.IsDeleted = false;
                existingInventory.DeletedAt = null;
                existingInventory.Quantity = 0;
                existingInventory.MinimumStockLevel = 0;
            }

            existingInventory.Equipment = equipment;
            existingInventory.UpdatedAt = _clock.Now;
            return;
        }

        var inventoryItem = new InventoryItem
        {
            Id = GenerateNextInventoryId(equipment.EquipmentId),
            EquipmentId = equipment.EquipmentId,
            Equipment = equipment,
            Quantity = 0,
            MinimumStockLevel = 0,
            CreatedAt = _clock.Now,
            UpdatedAt = _clock.Now
        };

        _db.InventoryItems.Add(inventoryItem);
        _db.InventoryTransactions.Add(new InventoryTransaction
        {
            InventoryItemId = inventoryItem.Id,
            InventoryItem = inventoryItem,
            ItemName = equipment.EquipmentName,
            Type = "Initial Stock",
            Quantity = 0,
            TransactionDate = _clock.Now,
            UserName = EquipmentAuditRole(createdBy, createdByUserId),
            CreatedByUserId = createdByUserId,
            ReferenceNumber = string.Empty,
            Purpose = string.Empty,
            IssuedTo = string.Empty,
            Remarks = $"Automatic inventory entry for {equipment.EquipmentName}",
            BalanceAfter = 0
        });
    }

    private void SyncInventoryQuantity(Equipment equipment)
    {
        var inventory = _db.InventoryItems.SingleOrDefault(item => item.EquipmentId == equipment.EquipmentId && !item.IsDeleted);
        if (inventory is null) return;
        inventory.Quantity = equipment.TotalQuantity;
        inventory.UpdatedAt = _clock.Now;
    }

    private void AddBrokenStockOutTransaction(Equipment equipment, int quantity, string? userName, int? userId)
    {
        var inventory = _db.InventoryItems.SingleOrDefault(item => item.EquipmentId == equipment.EquipmentId && !item.IsDeleted);
        if (inventory is null) return;

        _db.InventoryTransactions.Add(new InventoryTransaction
        {
            InventoryItemId = inventory.Id,
            InventoryItem = inventory,
            ItemName = equipment.EquipmentName,
            Type = "Stock Out",
            Quantity = quantity,
            TransactionDate = _clock.Now,
            UserName = EquipmentAuditRole(userName, userId),
            CreatedByUserId = userId,
            ReferenceNumber = GenerateNextInventoryReference(_clock.Now.Year),
            Purpose = "Equipment Management",
            IssuedTo = string.Empty,
            Remarks = "Equipment marked as Broken.",
            BalanceAfter = inventory.Quantity
        });
    }

    private string GenerateNextInventoryReference(int year)
    {
        _db.Database.ExecuteSqlRaw(@"
DECLARE @lockResult int;
EXEC @lockResult = sys.sp_getapplock
    @Resource = N'RMJHR.StockNumberGeneration',
    @LockMode = N'Exclusive',
    @LockOwner = N'Transaction',
    @LockTimeout = 10000;
IF @lockResult < 0 THROW 51001, 'Stock number generation is busy.', 1;");

        var prefix = StockNumberGenerator.Prefix(year);
        var stockNumbers = _db.StockInHeaders.AsNoTracking()
            .Where(item => item.StockNumber.StartsWith(prefix))
            .Select(item => item.StockNumber)
            .AsEnumerable()
            .Concat(_db.InventoryTransactions.AsNoTracking()
                .Where(item => item.ReferenceNumber.StartsWith(prefix))
                .Select(item => item.ReferenceNumber)
                .AsEnumerable())
            .ToList();

        var candidate = StockNumberGenerator.Next(year, stockNumbers);
        while (_db.StockInHeaders.Any(item => item.StockNumber == candidate) ||
            _db.InventoryTransactions.Any(item => item.ReferenceNumber == candidate))
        {
            stockNumbers.Add(candidate);
            candidate = StockNumberGenerator.Next(year, stockNumbers);
        }
        return candidate;
    }

    private string GenerateNextId()
    {
        var nextNumber = _db.Equipment
            .AsNoTracking()
            .Select(item => item.EquipmentId)
            .AsEnumerable()
            .Select(EquipmentNumber)
            .DefaultIfEmpty(0)
            .Max() + 1;

        var candidate = BuildEquipmentId(nextNumber);
        while (_db.Equipment.Any(item => item.EquipmentId == candidate))
        {
            candidate = BuildEquipmentId(++nextNumber);
        }

        return candidate;
    }

    private static int EquipmentNumber(string id)
    {
        var prefixLength = id.StartsWith("EQ-", StringComparison.OrdinalIgnoreCase) ? 3 :
            id.StartsWith("EQP-", StringComparison.OrdinalIgnoreCase) ? 4 : 0;
        return prefixLength > 0 && int.TryParse(id[prefixLength..], out var number) ? number : 0;
    }

    private static string BuildEquipmentId(int number) => $"EQP-{number:D3}";

    private string GenerateNextInventoryId(string equipmentId)
    {
        var equipmentNumber = EquipmentNumber(equipmentId);
        if (equipmentNumber > 0)
        {
            var matchingCandidate = BuildInventoryId(equipmentNumber);
            if (!_db.InventoryItems.Any(item => item.Id == matchingCandidate))
                return matchingCandidate;
        }

        var nextNumber = _db.InventoryItems
            .AsNoTracking()
            .Select(item => item.Id)
            .AsEnumerable()
            .Select(InventoryNumber)
            .DefaultIfEmpty(0)
            .Max() + 1;

        var candidate = BuildInventoryId(nextNumber);
        while (_db.InventoryItems.Any(item => item.Id == candidate))
        {
            candidate = BuildInventoryId(++nextNumber);
        }

        return candidate;
    }

    private static int InventoryNumber(string id) =>
        id.StartsWith("INV-", StringComparison.OrdinalIgnoreCase) && int.TryParse(id[4..], out var number) ? number : 0;

    private static string BuildInventoryId(int number) => $"INV-{number:D3}";
    private static string Normalize(string? value) => value?.Trim() ?? string.Empty;
    private static string? NormalizeOptionalDescription(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrWhiteSpace(trimmed) ? null : trimmed;
    }

    private static EquipmentOperationResult Success(string message, Equipment? equipment = null) => new(true, message, equipment);
    private static EquipmentOperationResult Failure(string message) => new(false, message);
    private static EquipmentCategoryOperationResult CategorySuccess(string message, EquipmentCategory category) => new(true, message, category);
    private static EquipmentCategoryOperationResult CategoryFailure(string message) => new(false, message);

    private static EquipmentCategory CloneCategory(EquipmentCategory category) =>
        new()
        {
            CategoryId = category.CategoryId,
            CategoryName = category.CategoryName,
            IsActive = category.IsActive,
            IsDeleted = category.IsDeleted
        };

    private static Equipment CloneEquipment(Equipment item, IReadOnlyList<EquipmentRepairHistory>? history = null) =>
        new()
        {
            EquipmentId = item.EquipmentId,
            EquipmentName = item.EquipmentName,
            CategoryId = item.CategoryId,
            Category = item.Category is null ? null! : new EquipmentCategory
            {
                CategoryId = item.Category.CategoryId,
                CategoryName = item.Category.CategoryName,
                IsActive = item.Category.IsActive,
                IsDeleted = item.Category.IsDeleted
            },
            SerialNumber = item.SerialNumber,
            AssetNumber = item.AssetNumber,
            TotalQuantity = item.TotalQuantity,
            AvailableQuantity = item.AvailableQuantity,
            UnderRepairQuantity = item.UnderRepairQuantity,
            DamagedQuantity = item.DamagedQuantity,
            BrokenQuantity = item.BrokenQuantity,
            RowVersion = item.RowVersion.ToArray(),
            Brand = item.Brand,
            Model = item.Model,
            Description = item.Description,
            Status = item.UnderRepairQuantity > 0
                ? EquipmentStatuses.UnderRepair
                : item.DamagedQuantity > 0
                    ? EquipmentStatuses.Damaged
                    : item.TotalQuantity == 0 && item.BrokenQuantity > 0
                        ? EquipmentStatuses.Broken
                        : EquipmentStatuses.Active,
            PurchaseDate = item.PurchaseDate,
            Location = item.Location,
            Notes = item.Notes,
            Image = item.Image,
            RepairHistory = history is null ? new List<EquipmentRepairHistory>() : history.Select(CloneHistory).ToList()
        };


    private static EquipmentRepairHistory CloneHistory(EquipmentRepairHistory item) =>
        new()
        {
            RepairHistoryId = item.RepairHistoryId,
            EquipmentId = item.EquipmentId,
            EquipmentNameSnapshot = item.EquipmentNameSnapshot,
            ActionType = item.ActionType,
            Quantity = item.Quantity,
            PreviousStatus = item.PreviousStatus,
            NewStatus = item.NewStatus,
            Remarks = item.Remarks,
            CreatedDate = item.CreatedDate,
            CreatedBy = EquipmentAuditRoleFromStoredValue(item.CreatedByUser?.Role, item.CreatedBy),
            CreatedByUserId = item.CreatedByUserId,
            CreatedByUser = item.CreatedByUser
        };

    private string EquipmentAuditRole(string? submittedRole, int? userId, string? storedValue = null)
    {
        var role = userId.HasValue
            ? _db.Users.AsNoTracking()
                .Where(user => user.Id == userId.Value)
                .Select(user => user.Role)
                .SingleOrDefault()
            : submittedRole;

        return EquipmentAuditRoleFromStoredValue(role, storedValue);
    }

    private static string EquipmentAuditRoleFromStoredValue(string? role, string? storedValue = null) =>
        AppRoles.NormalizeStoredRole(role) switch
        {
            AppRoles.Admin => AppRoles.AdminLabel,
            AppRoles.EquipmentInventoryStaff => AppRoles.EquipmentInventoryStaffLabel,
            _ => storedValue is not null && storedValue.Equals(AppRoles.AdminLabel, StringComparison.OrdinalIgnoreCase)
                ? AppRoles.AdminLabel
                : AppRoles.EquipmentInventoryStaffLabel
        };
}
