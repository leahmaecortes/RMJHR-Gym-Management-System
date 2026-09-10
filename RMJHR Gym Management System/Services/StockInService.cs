using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using RMJHR_Gym_Management_System.Data;
using RMJHR_Gym_Management_System.Models;

namespace RMJHR_Gym_Management_System.Services;

public sealed class StockInService : IStockInService
{
    private readonly ApplicationDbContext _db;
    private readonly IAppDateTimeProvider _clock;

    public StockInService(ApplicationDbContext db, IAppDateTimeProvider clock)
    {
        _db = db;
        _clock = clock;
    }

    public async Task<string> PreviewNextStockNumberAsync()
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var stockNumber = await ResolveStockNumberAsync(_clock.Now.Year, null);
        await transaction.CommitAsync();
        return stockNumber;
    }

    public async Task<StockInOperationResult> CreateDeliveryAsync(InventoryStockInForm form, string? userName, int? userId = null)
    {
        var validationMessage = ValidateForm(form);
        if (!string.IsNullOrWhiteSpace(validationMessage)) return Failure(validationMessage);

        // Keep the service protected even if it is called outside the Razor Page handler.
        var actor = userId.HasValue
            ? await _db.Users.AsNoTracking().SingleOrDefaultAsync(item => item.Id == userId.Value && item.IsActive)
            : null;
        var actorRole = AppRoles.NormalizeStoredRole(actor?.Role);
        if (actor is null || (actorRole != AppRoles.Admin && actorRole != AppRoles.EquipmentInventoryStaff))
            return Failure("Only Admin and Equipment and Inventory Staff can create stock-in transactions.");

        await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            var requestedItems = BuildRequestedItems(form);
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

            var now = _clock.Now;
            var stockNumber = await ResolveStockNumberAsync(now.Year, form.StockNumber);
            var createdBy = await AuditRoleAsync(userName, userId);
            var header = BuildHeader(form, stockNumber, createdBy, userId, now);

            _db.StockInHeaders.Add(header);
            await _db.SaveChangesAsync();

            var changedItemIds = new List<string>();
            var inventoryById = inventoryItems.ToDictionary(item => item.Id, StringComparer.OrdinalIgnoreCase);

            foreach (var requestedItem in requestedItems)
            {
                var item = inventoryById[requestedItem.ItemId];
                var newQuantity = checked(item.Quantity + requestedItem.QuantityAdded);
                item.Equipment!.SetTotalQuantityFromInventory(newQuantity);
                item.Quantity = newQuantity;
                item.UpdatedAt = now;

                _db.StockInItems.Add(BuildDeliveryItem(header.Id, item, requestedItem.QuantityAdded, newQuantity));
                _db.InventoryTransactions.Add(BuildInventoryHistory(item, requestedItem.QuantityAdded, newQuantity, stockNumber, createdBy, userId, now));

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
        catch (SqlException)
        {
            await transaction.RollbackAsync();
            return Failure("The stock-in delivery could not be saved because stock number generation is busy. Please try again.");
        }
    }

    public IReadOnlyList<StockInDeliverySummary> GetDeliveryHistory(int take = 8) => _db.StockInHeaders
        .AsNoTracking()
        .OrderByDescending(header => header.CreatedDate)
        .ThenByDescending(header => header.Id)
        .Take(take)
        .Select(header => new
        {
            header.Id,
            header.StockNumber,
            header.DeliveryDate,
            Supplier = header.Supplier ?? string.Empty,
            ItemCount = header.Items.Count,
            TotalQuantity = header.Items.Sum(item => item.Quantity),
            header.Remarks,
            header.CreatedBy,
            CreatedByUserRole = header.CreatedByUser == null ? null : header.CreatedByUser.Role
        })
        .ToList()
        .Select(header => new StockInDeliverySummary(
            header.Id,
            header.StockNumber,
            header.DeliveryDate,
            header.Supplier ?? string.Empty,
            header.ItemCount,
            header.TotalQuantity,
            header.Remarks,
            StaffDisplayName.ForStockReportRole(null, header.CreatedBy, _db.Users.AsNoTracking().ToList())))
        .ToList();

    public StockInDeliveryDetails? GetDeliveryDetails(string stockNumber)
    {
        var normalizedStockNumber = Normalize(stockNumber);
        if (string.IsNullOrWhiteSpace(normalizedStockNumber)) return null;

        var header = _db.StockInHeaders
            .AsNoTracking()
            .Where(header => header.StockNumber == normalizedStockNumber)
            .Select(header => new
            {
                header.StockNumber,
                header.DeliveryDate,
                Supplier = header.Supplier ?? string.Empty,
                header.ReferenceNumber,
                header.Remarks,
                header.CreatedBy,
                CreatedByUserRole = header.CreatedByUser == null ? null : header.CreatedByUser.Role,
                Items = header.Items
                    .OrderBy(item => item.EquipmentNameSnapshot)
                    .Select(item => new
                    {
                        item.EquipmentId,
                        item.EquipmentNameSnapshot,
                        Description = item.Equipment == null ? string.Empty : item.Equipment.Description ?? string.Empty,
                        item.Quantity,
                        item.BalanceAfter
                    })
                    .ToList()
            })
            .FirstOrDefault();

        return header is null
            ? null
            : new StockInDeliveryDetails(
                header.StockNumber,
                header.DeliveryDate,
                header.Supplier ?? string.Empty,
                header.ReferenceNumber,
                header.Remarks,
                StaffDisplayName.ForStockReportRole(null, header.CreatedBy, _db.Users.AsNoTracking().ToList()),
                header.Items
                    .Select(item => new StockInDeliveryItemDetails(
                        item.EquipmentId,
                        item.EquipmentNameSnapshot,
                        item.Description,
                        item.Quantity,
                        item.BalanceAfter))
                    .ToList());
    }

    private string ValidateForm(InventoryStockInForm form)
    {
        if (form.DeliveryDate == default) return "Delivery date is required.";
        if (form.DeliveryDate.Date > _clock.Today) return "Delivery Date cannot be in the future.";
        if (form.Items.Count == 0) return "Add at least one equipment item before saving.";
        if (form.Items.Any(item => string.IsNullOrWhiteSpace(item.ItemId))) return "Select an inventory item for every row.";
        if (form.Items.Any(item => item.QuantityAdded < 1)) return "Quantity added must be at least 1.";

        var duplicateItem = form.Items
            .Select(item => Normalize(item.ItemId))
            .GroupBy(itemId => itemId, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(group => group.Count() > 1);
        return duplicateItem is null ? string.Empty : "Duplicate equipment rows are not allowed in the same delivery.";
    }

    private static IReadOnlyList<RequestedStockInItem> BuildRequestedItems(InventoryStockInForm form) => form.Items
        .Select(item => new RequestedStockInItem(Normalize(item.ItemId), item.QuantityAdded))
        .ToList();

    private static StockInHeader BuildHeader(InventoryStockInForm form, string stockNumber, string createdBy, int? createdByUserId, DateTime now) => new()
    {
        StockNumber = stockNumber,
        DeliveryDate = form.DeliveryDate.Date,
        Supplier = NormalizeOptional(form.Supplier),
        ReferenceNumber = string.Empty,
        Remarks = string.Empty,
        CreatedBy = createdBy,
        CreatedByUserId = createdByUserId,
        CreatedDate = now,
        LastUpdated = now,
        Status = StockInStatuses.Completed
    };

    private static StockInItem BuildDeliveryItem(long headerId, InventoryItem item, int quantityAdded, int balanceAfter) => new()
    {
        StockInHeaderId = headerId,
        InventoryItemId = item.Id,
        EquipmentId = item.EquipmentId,
        EquipmentNameSnapshot = item.Equipment!.EquipmentName,
        Quantity = quantityAdded,
        BalanceAfter = balanceAfter
    };

    private static InventoryTransaction BuildInventoryHistory(
        InventoryItem item,
        int quantityAdded,
        int balanceAfter,
        string stockNumber,
        string createdBy,
        int? createdByUserId,
        DateTime now) => new()
        {
            InventoryItemId = item.Id,
            ItemName = item.Equipment!.EquipmentName,
            Type = "Stock In",
            Quantity = quantityAdded,
            TransactionDate = now,
            UserName = createdBy,
            CreatedByUserId = createdByUserId,
            ReferenceNumber = stockNumber,
            Purpose = string.Empty,
            IssuedTo = string.Empty,
            Remarks = "Stock-in delivery received.",
            BalanceAfter = balanceAfter
        };

    private async Task<string> ResolveStockNumberAsync(int year, string? preferredStockNumber)
    {
        await _db.Database.ExecuteSqlRawAsync(@"
DECLARE @lockResult int;
EXEC @lockResult = sys.sp_getapplock
    @Resource = N'RMJHR.StockNumberGeneration',
    @LockMode = N'Exclusive',
    @LockOwner = N'Transaction',
    @LockTimeout = 10000;
IF @lockResult < 0 THROW 51001, 'Stock number generation is busy.', 1;");

        var normalizedPreferred = Normalize(preferredStockNumber);
        if (StockNumberGenerator.IsValid(normalizedPreferred, year) &&
            !await StockNumberExistsAsync(normalizedPreferred))
        {
            return normalizedPreferred;
        }

        var stockNumbers = await GetExistingStockNumbersAsync(year);
        var candidate = StockNumberGenerator.Next(year, stockNumbers);
        while (await StockNumberExistsAsync(candidate))
            candidate = StockNumberGenerator.Next(year, stockNumbers.Append(candidate));
        return candidate;
    }

    private async Task<List<string>> GetExistingStockNumbersAsync(int year)
    {
        var prefix = StockNumberGenerator.Prefix(year);
        var stockInNumbers = await _db.StockInHeaders
            .AsNoTracking()
            .Where(item => item.StockNumber.StartsWith(prefix))
            .Select(item => item.StockNumber)
            .ToListAsync();

        var movementNumbers = await _db.InventoryTransactions
            .AsNoTracking()
            .Where(item => item.ReferenceNumber.StartsWith(prefix))
            .Select(item => item.ReferenceNumber)
            .ToListAsync();

        return stockInNumbers.Concat(movementNumbers).ToList();
    }

    private async Task<bool> StockNumberExistsAsync(string stockNumber) =>
        await _db.StockInHeaders.AnyAsync(item => item.StockNumber == stockNumber) ||
        await _db.InventoryTransactions.AnyAsync(item => item.ReferenceNumber == stockNumber);

    private IReadOnlyList<InventoryItem> LoadChangedItems(IEnumerable<string> itemIds) => _db.InventoryItems
        .AsNoTracking()
        .Include(item => item.Equipment)
        .Where(item => itemIds.Contains(item.Id))
        .OrderBy(item => item.Equipment!.EquipmentName)
        .ToList();

    private static StockInOperationResult Failure(string message) => new(false, message);
    private static string AuditName(string? value)
    {
        var normalized = Normalize(value);
        return string.IsNullOrWhiteSpace(normalized) ? "System" : normalized;
    }

    private async Task<string> AuditRoleAsync(string? value, int? userId)
    {
        var user = userId.HasValue
            ? await _db.Users.AsNoTracking().SingleOrDefaultAsync(item => item.Id == userId.Value)
            : null;
        return StaffDisplayName.ForStockReportRole(user, AuditName(value));
    }

    private static string Normalize(string? value) => value?.Trim() ?? string.Empty;
    private static string? NormalizeOptional(string? value)
    {
        var normalized = Normalize(value);
        return string.IsNullOrWhiteSpace(normalized) ? null : normalized;
    }

    private sealed record RequestedStockInItem(string ItemId, int QuantityAdded);
}
