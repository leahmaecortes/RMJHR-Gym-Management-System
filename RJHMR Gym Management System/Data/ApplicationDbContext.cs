using Microsoft.EntityFrameworkCore;
using RJHMR_Gym_Management_System.Models;

namespace RJHMR_Gym_Management_System.Data;

public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options) { }

    public DbSet<Equipment> Equipment => Set<Equipment>();
    public DbSet<EquipmentCategory> EquipmentCategories => Set<EquipmentCategory>();
    public DbSet<EquipmentRepairHistory> EquipmentRepairHistory => Set<EquipmentRepairHistory>();
    public DbSet<InventoryItem> InventoryItems => Set<InventoryItem>();
    public DbSet<InventoryTransaction> InventoryTransactions => Set<InventoryTransaction>();
    public DbSet<StockInHeader> StockInHeaders => Set<StockInHeader>();
    public DbSet<StockInItem> StockInItems => Set<StockInItem>();
    public DbSet<User> Users => Set<User>();
    public DbSet<AdministratorSecurityPin> AdministratorSecurityPins => Set<AdministratorSecurityPin>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        var equipment = modelBuilder.Entity<Equipment>();
        equipment.ToTable("Equipment", table => table.HasCheckConstraint("CK_Equipment_QuantityBalance", "[TotalQuantity] >= 0 AND [AvailableQuantity] >= 0 AND [UnderRepairQuantity] >= 0 AND [DamagedQuantity] >= 0 AND [BrokenQuantity] >= 0 AND [TotalQuantity] = [AvailableQuantity] + [UnderRepairQuantity] + [DamagedQuantity]"));
        equipment.HasKey(item => item.EquipmentId);
        equipment.Property(item => item.EquipmentId).HasMaxLength(50).HasColumnName("EquipmentId").ValueGeneratedNever();
        equipment.Property(item => item.EquipmentName).HasMaxLength(120).IsRequired().HasColumnName("EquipmentName");
        equipment.Property(item => item.Description);
        equipment.HasOne(item => item.Category).WithMany(category => category.Equipment)
            .HasForeignKey(item => item.CategoryId).OnDelete(DeleteBehavior.Restrict);
        equipment.Property(item => item.SerialNumber).HasMaxLength(80);
        equipment.Property(item => item.AssetNumber).HasMaxLength(80);
        equipment.Property(item => item.TotalQuantity).HasDefaultValue(0);
        equipment.Property(item => item.AvailableQuantity).HasDefaultValue(0);
        equipment.Property(item => item.UnderRepairQuantity).HasDefaultValue(0);
        equipment.Property(item => item.DamagedQuantity).HasDefaultValue(0);
        equipment.Property(item => item.BrokenQuantity).HasDefaultValue(0);
        equipment.Property(item => item.RowVersion).IsRowVersion();
        equipment.HasIndex(item => item.EquipmentName);

        var category = modelBuilder.Entity<EquipmentCategory>();
        category.ToTable("EquipmentCategories");
        category.HasKey(item => item.CategoryId);
        category.Property(item => item.CategoryName).HasMaxLength(100).IsRequired();
        category.Property(item => item.IsActive).HasDefaultValue(true);
        category.Property(item => item.IsDeleted).HasDefaultValue(false);
        category.HasIndex(item => item.CategoryName).IsUnique();
        category.HasData(
            new EquipmentCategory { CategoryId = 1, CategoryName = "Cardio Equipment", IsActive = true },
            new EquipmentCategory { CategoryId = 2, CategoryName = "Strength Equipment", IsActive = true },
            new EquipmentCategory { CategoryId = 3, CategoryName = "Free Weights", IsActive = true },
            new EquipmentCategory { CategoryId = 4, CategoryName = "Benches", IsActive = true },
            new EquipmentCategory { CategoryId = 5, CategoryName = "Functional Training Equipment", IsActive = true },
            new EquipmentCategory { CategoryId = 6, CategoryName = "Resistance Equipment", IsActive = true },
            new EquipmentCategory { CategoryId = 7, CategoryName = "Gym Accessories", IsActive = true },
            new EquipmentCategory { CategoryId = 8, CategoryName = "Recovery Equipment", IsActive = true },
            new EquipmentCategory { CategoryId = 9, CategoryName = "Storage Equipment", IsActive = true });

        var history = modelBuilder.Entity<EquipmentRepairHistory>();
        history.ToTable("EquipmentRepairHistory");
        history.HasKey(item => item.RepairHistoryId);
        history.Property(item => item.ActionType).HasMaxLength(30).IsRequired();
        history.Property(item => item.EquipmentNameSnapshot).HasMaxLength(120).IsRequired();
        history.Property(item => item.EquipmentId).HasMaxLength(50).IsRequired();
        history.Property(item => item.PreviousStatus).HasMaxLength(30).IsRequired();
        history.Property(item => item.NewStatus).HasMaxLength(30).IsRequired();
        history.Property(item => item.Remarks).HasMaxLength(500);
        history.Property(item => item.CreatedBy).HasMaxLength(120);
        history.HasOne(item => item.Equipment).WithMany(item => item.RepairHistory).HasForeignKey(item => item.EquipmentId).OnDelete(DeleteBehavior.Cascade);
        history.HasIndex(item => new { item.EquipmentId, item.CreatedDate });

        var inventory = modelBuilder.Entity<InventoryItem>();
        inventory.ToTable("InventoryItems", table => table.HasCheckConstraint(
            "CK_InventoryItems_NonNegative",
            "[Quantity] >= 0 AND [MinimumStockLevel] >= 0"));
        inventory.HasKey(item => item.Id);
        inventory.Property(item => item.Id).HasMaxLength(20).ValueGeneratedNever();
        inventory.Property(item => item.EquipmentId).HasMaxLength(50).IsRequired();
        inventory.Property(item => item.StorageLocation).HasMaxLength(120).IsRequired();
        inventory.Property(item => item.Notes).HasMaxLength(500).IsRequired();
        inventory.Property(item => item.RowVersion).IsRowVersion();
        inventory.HasOne(item => item.Equipment)
            .WithOne(item => item.InventoryItem)
            .HasForeignKey<InventoryItem>(item => item.EquipmentId)
            .OnDelete(DeleteBehavior.Restrict);
        inventory.HasIndex(item => item.EquipmentId)
            .IsUnique()
            .HasFilter("[IsDeleted] = 0");

        var inventoryTransaction = modelBuilder.Entity<InventoryTransaction>();
        inventoryTransaction.ToTable("InventoryTransactions", table => table.HasCheckConstraint(
            "CK_InventoryTransactions_NonNegativeQuantity",
            "[Quantity] >= 0 AND [BalanceAfter] >= 0"));
        inventoryTransaction.HasKey(item => item.Id);
        inventoryTransaction.Property(item => item.InventoryItemId).HasMaxLength(20).IsRequired();
        inventoryTransaction.Property(item => item.ItemName).HasMaxLength(120).IsRequired();
        inventoryTransaction.Property(item => item.Type).HasMaxLength(40).IsRequired();
        inventoryTransaction.Property(item => item.UserName).HasMaxLength(100).IsRequired();
        inventoryTransaction.Property(item => item.ReferenceNumber).HasMaxLength(120).IsRequired();
        inventoryTransaction.Property(item => item.Purpose).HasMaxLength(120).IsRequired();
        inventoryTransaction.Property(item => item.IssuedTo).HasMaxLength(120).IsRequired();
        inventoryTransaction.Property(item => item.Remarks).HasMaxLength(500).IsRequired();
        inventoryTransaction.Property(item => item.IsVoided).HasDefaultValue(false);
        inventoryTransaction.Property(item => item.VoidedBy).HasMaxLength(100).IsRequired();
        inventoryTransaction.HasOne(item => item.InventoryItem)
            .WithMany()
            .HasForeignKey(item => item.InventoryItemId)
            .OnDelete(DeleteBehavior.Restrict);
        inventoryTransaction.HasIndex(item => new { item.InventoryItemId, item.TransactionDate });

        var stockInHeader = modelBuilder.Entity<StockInHeader>();
        stockInHeader.ToTable("StockInHeaders");
        stockInHeader.HasKey(item => item.Id);
        stockInHeader.Property(item => item.StockNumber).HasMaxLength(30).IsRequired();
        stockInHeader.Property(item => item.Supplier).HasMaxLength(120).IsRequired();
        stockInHeader.Property(item => item.ReferenceNumber).HasMaxLength(120).IsRequired();
        stockInHeader.Property(item => item.Remarks).HasMaxLength(500).IsRequired();
        stockInHeader.Property(item => item.CreatedBy).HasMaxLength(100).IsRequired();
        stockInHeader.Property(item => item.Status).HasMaxLength(30).IsRequired();
        stockInHeader.Property(item => item.VoidedBy).HasMaxLength(100).IsRequired();
        stockInHeader.HasIndex(item => item.StockNumber).IsUnique();

        var stockInItem = modelBuilder.Entity<StockInItem>();
        stockInItem.ToTable("StockInItems", table => table.HasCheckConstraint(
            "CK_StockInItems_PositiveQuantity",
            "[Quantity] > 0 AND [BalanceAfter] >= 0"));
        stockInItem.HasKey(item => item.Id);
        stockInItem.Property(item => item.InventoryItemId).HasMaxLength(20).IsRequired();
        stockInItem.Property(item => item.EquipmentId).HasMaxLength(50).IsRequired();
        stockInItem.Property(item => item.EquipmentNameSnapshot).HasMaxLength(120).IsRequired();
        stockInItem.HasOne(item => item.StockInHeader)
            .WithMany(item => item.Items)
            .HasForeignKey(item => item.StockInHeaderId)
            .OnDelete(DeleteBehavior.Cascade);
        stockInItem.HasOne(item => item.InventoryItem)
            .WithMany()
            .HasForeignKey(item => item.InventoryItemId)
            .OnDelete(DeleteBehavior.Restrict);
        stockInItem.HasOne(item => item.Equipment)
            .WithMany()
            .HasForeignKey(item => item.EquipmentId)
            .OnDelete(DeleteBehavior.Restrict);
        stockInItem.HasIndex(item => new { item.StockInHeaderId, item.InventoryItemId }).IsUnique();

        var user = modelBuilder.Entity<User>();
        user.ToTable("Users");
        user.HasKey(item => item.Id);
        user.Property(item => item.FullName).HasMaxLength(100).IsRequired();
        user.Property(item => item.Username).HasMaxLength(50).IsRequired();
        user.Property(item => item.Password).IsRequired();
        user.Property(item => item.Role).IsRequired();
        user.Property(item => item.IsActive).HasDefaultValue(true);
        user.HasIndex(item => item.Username).IsUnique();

        var administratorPin = modelBuilder.Entity<AdministratorSecurityPin>();
        administratorPin.ToTable("AdministratorSecurityPins");
        administratorPin.HasKey(item => item.Id);
        administratorPin.Property(item => item.PinHash).HasMaxLength(500).IsRequired();
        administratorPin.Property(item => item.IsActive).HasDefaultValue(true);
        administratorPin.HasOne(item => item.AdministratorUser)
            .WithMany()
            .HasForeignKey(item => item.AdministratorUserId)
            .OnDelete(DeleteBehavior.Restrict);
        administratorPin.HasIndex(item => item.AdministratorUserId).IsUnique()
            .HasFilter("[IsActive] = 1");
    }
}
