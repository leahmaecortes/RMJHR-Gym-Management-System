using Microsoft.EntityFrameworkCore;
using RJHMR_Gym_Management_System.Models;

namespace RJHMR_Gym_Management_System.Data;

public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options) { }

    public DbSet<Equipment> Equipment => Set<Equipment>();
    public DbSet<EquipmentRepairHistory> EquipmentRepairHistory => Set<EquipmentRepairHistory>();
    public DbSet<InventoryItem> InventoryItems => Set<InventoryItem>();
    public DbSet<InventoryTransaction> InventoryTransactions => Set<InventoryTransaction>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        var equipment = modelBuilder.Entity<Equipment>();
        equipment.ToTable("Equipment", table => table.HasCheckConstraint("CK_Equipment_QuantityBalance", "[TotalQuantity] >= 0 AND [AvailableQuantity] >= 0 AND [UnderRepairQuantity] >= 0 AND [DamagedQuantity] >= 0 AND [TotalQuantity] = [AvailableQuantity] + [UnderRepairQuantity] + [DamagedQuantity]"));
        equipment.HasKey(item => item.EquipmentId);
        equipment.Property(item => item.EquipmentId).HasMaxLength(20).HasColumnName("EquipmentId").ValueGeneratedNever();
        equipment.Property(item => item.EquipmentName).HasMaxLength(120).IsRequired().HasColumnName("EquipmentName");
        equipment.Property(item => item.Category).HasMaxLength(80).HasDefaultValue("General");
        equipment.Property(item => item.SerialNumber).HasMaxLength(80);
        equipment.Property(item => item.AssetNumber).HasMaxLength(80);
        equipment.Property(item => item.TotalQuantity).HasDefaultValue(0);
        equipment.Property(item => item.AvailableQuantity).HasDefaultValue(0);
        equipment.Property(item => item.UnderRepairQuantity).HasDefaultValue(0);
        equipment.Property(item => item.DamagedQuantity).HasDefaultValue(0);
        equipment.Property(item => item.RowVersion).IsRowVersion();
        equipment.HasIndex(item => item.EquipmentName).IsUnique();

        var history = modelBuilder.Entity<EquipmentRepairHistory>();
        history.ToTable("EquipmentRepairHistory");
        history.HasKey(item => item.RepairHistoryId);
        history.Property(item => item.ActionType).HasMaxLength(30).IsRequired();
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
        inventory.Property(item => item.EquipmentId).HasMaxLength(20).IsRequired();
        inventory.Property(item => item.StorageLocation).HasMaxLength(120).IsRequired();
        inventory.Property(item => item.Notes).HasMaxLength(500).IsRequired();
        inventory.Property(item => item.RowVersion).IsRowVersion();
        inventory.HasOne(item => item.Equipment)
            .WithMany()
            .HasForeignKey(item => item.EquipmentId)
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
        inventoryTransaction.HasOne(item => item.InventoryItem)
            .WithMany()
            .HasForeignKey(item => item.InventoryItemId)
            .OnDelete(DeleteBehavior.Restrict);
        inventoryTransaction.HasIndex(item => new { item.InventoryItemId, item.TransactionDate });
    }
}
