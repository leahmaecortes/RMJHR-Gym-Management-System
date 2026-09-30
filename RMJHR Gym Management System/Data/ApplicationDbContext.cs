using Microsoft.EntityFrameworkCore;
using RMJHR_Gym_Management_System.Models;

namespace RMJHR_Gym_Management_System.Data;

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
    public DbSet<Member> Members => Set<Member>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<WalkInTransaction> WalkInTransactions => Set<WalkInTransaction>();
    public DbSet<Attendance> Attendance => Set<Attendance>();
    public DbSet<AttendanceQueueEntry> AttendanceQueueEntries => Set<AttendanceQueueEntry>();
    public DbSet<MembershipType> MembershipTypes => Set<MembershipType>();
    public DbSet<MemberMembership> MemberMemberships => Set<MemberMembership>();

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
        history.HasOne(item => item.CreatedByUser).WithMany().HasForeignKey(item => item.CreatedByUserId).OnDelete(DeleteBehavior.SetNull);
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
        inventoryTransaction.HasOne(item => item.CreatedByUser)
            .WithMany()
            .HasForeignKey(item => item.CreatedByUserId)
            .OnDelete(DeleteBehavior.SetNull);
        inventoryTransaction.HasIndex(item => new { item.InventoryItemId, item.TransactionDate });

        var stockInHeader = modelBuilder.Entity<StockInHeader>();
        stockInHeader.ToTable("StockInHeaders");
        stockInHeader.HasKey(item => item.Id);
        stockInHeader.Property(item => item.StockNumber).HasMaxLength(30).IsRequired();
        stockInHeader.Property(item => item.Supplier).HasMaxLength(120);
        stockInHeader.Property(item => item.ReferenceNumber).HasMaxLength(120).IsRequired();
        stockInHeader.Property(item => item.Remarks).HasMaxLength(500).IsRequired();
        stockInHeader.Property(item => item.CreatedBy).HasMaxLength(100).IsRequired();
        stockInHeader.Property(item => item.Status).HasMaxLength(30).IsRequired();
        stockInHeader.Property(item => item.VoidedBy).HasMaxLength(100).IsRequired();
        stockInHeader.HasOne(item => item.CreatedByUser)
            .WithMany()
            .HasForeignKey(item => item.CreatedByUserId)
            .OnDelete(DeleteBehavior.SetNull);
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
        user.Property(item => item.Email).HasMaxLength(254).IsRequired();
        user.Property(item => item.Password).IsRequired();
        user.Property(item => item.Role).IsRequired();
        user.Property(item => item.IsActive).HasDefaultValue(true);
        user.HasIndex(item => item.Username).IsUnique();
        user.HasIndex(item => item.Email).IsUnique();


        var member = modelBuilder.Entity<Member>();
        member.ToTable("Members");
        member.HasKey(item => item.Id);
        member.Property(item => item.MemberCode).HasMaxLength(30).IsRequired();
        member.Property(item => item.FirstName).HasMaxLength(100).IsRequired();
        member.Property(item => item.LastName).HasMaxLength(100).IsRequired();
        member.Property(item => item.Gender).HasMaxLength(30).IsRequired();
        member.Property(item => item.ContactNumber).HasMaxLength(30).IsRequired();
        member.Property(item => item.Address).HasMaxLength(250).IsRequired();
        member.Property(item => item.MembershipType).HasMaxLength(100).IsRequired();
        member.Property(item => item.IsActive).HasDefaultValue(true);
        member.Property(item => item.IsArchived).HasDefaultValue(false);
        member.Property(item => item.RestoredAt);
        member.Property(item => item.RestoredByUserId);
        member.HasIndex(item => item.IsArchived);
        member.ToTable("Members", table => table.HasCheckConstraint("CK_Members_MemberCode_Format", "[MemberCode] LIKE N'MBR-[0-9][0-9][0-9][0-9]'"));
        member.HasIndex(item => item.MemberCode).IsUnique();
        member.HasOne(item => item.CurrentMembershipType)
            .WithMany()
            .HasForeignKey(item => item.MembershipTypeId)
            .OnDelete(DeleteBehavior.Restrict);
        member.HasOne(item => item.CurrentMembership)
            .WithMany()
            .HasForeignKey(item => item.CurrentMembershipId)
            .OnDelete(DeleteBehavior.NoAction);

        var membershipType = modelBuilder.Entity<MembershipType>();
        membershipType.ToTable("MembershipTypes", table => table.HasCheckConstraint(
            "CK_MembershipTypes_ValidValues",
            "[Price] > 0 AND [DurationValue] > 0 AND [PlanCategory] IN (N'WalkIn', N'Subscription') AND [DurationUnit] IN (N'Day', N'Week', N'Month', N'Year') AND ([PlanCategory] <> N'WalkIn' OR ([Name] = N'Walk-In' AND ISNULL([Description], N'') = N'Single-day gym access' AND [DurationValue] = 1 AND [DurationUnit] = N'Day' AND [IsSubscription] = 0)) AND ([PlanCategory] <> N'Subscription' OR [IsSubscription] = 1)"));
        membershipType.HasKey(item => item.Id);
        membershipType.Property(item => item.Name).HasMaxLength(100).IsRequired();
        membershipType.Property(item => item.Description).HasMaxLength(500);
        membershipType.Property(item => item.PlanCategory).HasMaxLength(30).IsRequired();
        membershipType.Property(item => item.Price).HasPrecision(18, 2);
        membershipType.Property(item => item.DurationUnit).HasMaxLength(20).IsRequired();
        membershipType.Property(item => item.IsActive).HasDefaultValue(true);
        membershipType.Property(item => item.CreatedByUserId).HasMaxLength(100);
        membershipType.Property(item => item.UpdatedByUserId).HasMaxLength(100);
        membershipType.Property(item => item.RowVersion).IsRowVersion();
        membershipType.HasIndex(item => item.Name).IsUnique();
        membershipType.HasIndex(item => new { item.IsActive, item.PlanCategory });
        membershipType.HasIndex(item => item.PlanCategory).IsUnique().HasDatabaseName("IX_MembershipTypes_SingleWalkIn").HasFilter("[PlanCategory] = N'WalkIn'");
        membershipType.HasData(
            new MembershipType { Id = 1, Name = "Walk-In", Description = "Single-day gym access", PlanCategory = MembershipPlanCategories.WalkIn, Price = 150m, DurationValue = 1, DurationUnit = MembershipDurationUnits.Day, IsSubscription = false, IsActive = true, CreatedAt = new DateTime(2026, 7, 30, 0, 0, 0, DateTimeKind.Utc), CreatedByUserId = "System" },
            new MembershipType { Id = 2, Name = "Monthly", Description = "One-month gym membership", PlanCategory = MembershipPlanCategories.Subscription, Price = 500m, DurationValue = 1, DurationUnit = MembershipDurationUnits.Month, IsSubscription = true, IsActive = true, CreatedAt = new DateTime(2026, 7, 30, 0, 0, 0, DateTimeKind.Utc), CreatedByUserId = "System" });

        var memberMembership = modelBuilder.Entity<MemberMembership>();
        memberMembership.ToTable("MemberMemberships", table => table.HasCheckConstraint(
            "CK_MemberMemberships_NonNegativeAmounts",
            "[PriceSnapshot] >= 0 AND [AmountPaid] >= 0"));
        memberMembership.HasKey(item => item.Id);
        memberMembership.Property(item => item.MembershipTypeNameSnapshot).HasMaxLength(100).IsRequired();
        memberMembership.Property(item => item.PriceSnapshot).HasPrecision(18, 2);
        memberMembership.Property(item => item.AmountPaid).HasPrecision(18, 2);
        memberMembership.Property(item => item.Status).HasMaxLength(40).IsRequired();
        memberMembership.Property(item => item.PaymentStatus).HasMaxLength(40).IsRequired();
        memberMembership.Property(item => item.CreatedByUserId).HasMaxLength(100);
        memberMembership.Property(item => item.CancellationReason).HasMaxLength(500);
        memberMembership.Property(item => item.IsActive).HasDefaultValue(true);
        memberMembership.HasOne(item => item.Member)
            .WithMany(item => item.MembershipHistory)
            .HasForeignKey(item => item.MemberId)
            .OnDelete(DeleteBehavior.Restrict);
        memberMembership.HasOne(item => item.MembershipType)
            .WithMany(item => item.MemberMemberships)
            .HasForeignKey(item => item.MembershipTypeId)
            .OnDelete(DeleteBehavior.Restrict);
        memberMembership.HasIndex(item => new { item.MemberId, item.IsActive });
        memberMembership.HasIndex(item => new { item.MembershipTypeId, item.Status });

        var payment = modelBuilder.Entity<Payment>();
        payment.ToTable("Payments");
        payment.HasKey(item => item.Id);
        payment.Property(item => item.Amount).HasPrecision(18, 2);
        payment.Property(item => item.CashReceived).HasPrecision(18, 2);
        payment.Property(item => item.ChangeAmount).HasPrecision(18, 2);
        payment.Property(item => item.PaymentType).HasMaxLength(40).IsRequired();
        payment.Property(item => item.GCashReferenceNumber).HasMaxLength(80);
        payment.Property(item => item.Status).HasMaxLength(40).IsRequired();
        payment.Property(item => item.CustomerName).HasMaxLength(100);
        payment.Property(item => item.ContactNumber).HasMaxLength(30);
        payment.Property(item => item.MembershipTypeNameSnapshot).HasMaxLength(100).IsRequired();
        payment.Property(item => item.PriceSnapshot).HasPrecision(18, 2);
        payment.Property(item => item.ProcessedByUserId).HasMaxLength(100).IsRequired();
        payment.HasOne(item => item.Member)
            .WithMany()
            .HasForeignKey(item => item.MemberId)
            .OnDelete(DeleteBehavior.Restrict);
        payment.HasOne(item => item.MembershipType)
            .WithMany()
            .HasForeignKey(item => item.MembershipTypeId)
            .OnDelete(DeleteBehavior.Restrict);
        payment.HasOne(item => item.MemberMembership)
            .WithMany()
            .HasForeignKey(item => item.MemberMembershipId)
            .OnDelete(DeleteBehavior.NoAction);
        payment.HasIndex(item => item.PaymentDate);
        payment.HasIndex(item => item.MemberMembershipId).IsUnique().HasFilter("[MemberMembershipId] IS NOT NULL");
        payment.HasIndex(item => item.GCashReferenceNumber).IsUnique().HasFilter("[GCashReferenceNumber] IS NOT NULL AND [GCashReferenceNumber] <> N''");

        var walkInTransaction = modelBuilder.Entity<WalkInTransaction>();
        walkInTransaction.ToTable("WalkInTransactions");
        walkInTransaction.HasKey(item => item.Id);
        walkInTransaction.Property(item => item.CustomerName).HasMaxLength(100).IsRequired();
        walkInTransaction.Property(item => item.ContactNumber).HasMaxLength(30);
        walkInTransaction.Property(item => item.WalkInPlanNameSnapshot).HasMaxLength(100).IsRequired();
        walkInTransaction.Property(item => item.PriceSnapshot).HasPrecision(18, 2);
        walkInTransaction.Property(item => item.AmountPaid).HasPrecision(18, 2);
        walkInTransaction.Property(item => item.ProcessedByUserId).HasMaxLength(100).IsRequired();
        walkInTransaction.HasOne(item => item.Payment)
            .WithOne()
            .HasForeignKey<WalkInTransaction>(item => item.PaymentId)
            .OnDelete(DeleteBehavior.Restrict);
        walkInTransaction.HasOne(item => item.MembershipType)
            .WithMany()
            .HasForeignKey(item => item.MembershipTypeId)
            .OnDelete(DeleteBehavior.Restrict);
        walkInTransaction.HasIndex(item => item.PaymentId).IsUnique();
        walkInTransaction.HasIndex(item => item.WalkInDate);

        var attendance = modelBuilder.Entity<Attendance>();
        attendance.ToTable("Attendance", table => table.HasCheckConstraint(
            "CK_Attendance_ValidType",
            "([AttendanceType] = N'Member' AND [MemberId] IS NOT NULL AND [WalkInName] IS NULL) OR ([AttendanceType] = N'WalkIn' AND [MemberId] IS NULL AND [WalkInName] IS NOT NULL)"));
        attendance.HasKey(item => item.Id);
        attendance.Property(item => item.AttendanceType).HasMaxLength(20).IsRequired();
        attendance.Property(item => item.WalkInName).HasMaxLength(120);
        attendance.Property(item => item.RecordedByUserId).HasMaxLength(100);
        attendance.Property(item => item.CreatedAt).HasDefaultValueSql("getdate()");
        attendance.Property(item => item.CheckInDateTime).HasDefaultValueSql("getdate()");
        attendance.HasOne(item => item.Member)
            .WithMany()
            .HasForeignKey(item => item.MemberId)
            .OnDelete(DeleteBehavior.Restrict);
        attendance.HasIndex(item => new { item.MemberId, item.Date });
        attendance.HasIndex(item => item.CheckInDateTime);
        attendance.HasIndex(item => new { item.AttendanceType, item.Date });

        var attendanceQueue = modelBuilder.Entity<AttendanceQueueEntry>();
        attendanceQueue.ToTable("AttendanceQueueEntries", table =>
        {
            table.HasCheckConstraint(
                "CK_AttendanceQueueEntries_ValidType",
                "([EntryType] = N'Member' AND [MemberId] IS NOT NULL AND [WalkInTransactionId] IS NULL) OR ([EntryType] = N'WalkIn' AND [MemberId] IS NULL AND [WalkInTransactionId] IS NOT NULL)");
            table.HasCheckConstraint(
                "CK_AttendanceQueueEntries_ValidStatus",
                "[Status] IN (N'Waiting', N'Serving', N'Completed', N'Cancelled')");
        });
        attendanceQueue.HasKey(item => item.Id);
        attendanceQueue.Property(item => item.EntryType).HasMaxLength(20).IsRequired();
        attendanceQueue.Property(item => item.DisplayName).HasMaxLength(120).IsRequired();
        attendanceQueue.Property(item => item.ReferenceCode).HasMaxLength(80).IsRequired();
        attendanceQueue.Property(item => item.PlanName).HasMaxLength(100).IsRequired();
        attendanceQueue.Property(item => item.Status).HasMaxLength(20).IsRequired();
        attendanceQueue.Property(item => item.CreatedBy).HasMaxLength(100).IsRequired();
        attendanceQueue.Property(item => item.UpdatedBy).HasMaxLength(100);
        attendanceQueue.HasOne(item => item.Member)
            .WithMany()
            .HasForeignKey(item => item.MemberId)
            .OnDelete(DeleteBehavior.Restrict);
        attendanceQueue.HasOne(item => item.WalkInTransaction)
            .WithMany()
            .HasForeignKey(item => item.WalkInTransactionId)
            .OnDelete(DeleteBehavior.Restrict);
        attendanceQueue.HasOne(item => item.Attendance)
            .WithMany()
            .HasForeignKey(item => item.AttendanceId)
            .OnDelete(DeleteBehavior.NoAction);
        attendanceQueue.HasIndex(item => new { item.Status, item.QueuedAt });
        attendanceQueue.HasIndex(item => item.Status)
            .IsUnique()
            .HasFilter("[Status] = N'Serving'");
        attendanceQueue.HasIndex(item => item.MemberId)
            .IsUnique()
            .HasFilter("[MemberId] IS NOT NULL AND [Status] IN (N'Waiting', N'Serving')");
        attendanceQueue.HasIndex(item => item.WalkInTransactionId)
            .IsUnique()
            .HasFilter("[WalkInTransactionId] IS NOT NULL AND [Status] IN (N'Waiting', N'Serving')");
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

