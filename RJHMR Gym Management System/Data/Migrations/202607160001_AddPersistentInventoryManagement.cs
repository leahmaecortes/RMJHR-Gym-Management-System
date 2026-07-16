using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RJHMR_Gym_Management_System.Data;

#nullable disable

namespace RJHMR_Gym_Management_System.Data.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("202607160001_AddPersistentInventoryManagement")]
public partial class AddPersistentInventoryManagement : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Equipment metadata is additive so existing records remain valid.
        migrationBuilder.Sql(@"
IF COL_LENGTH(N'dbo.Equipment', N'Category') IS NULL
    ALTER TABLE dbo.Equipment ADD Category nvarchar(80) NOT NULL CONSTRAINT DF_Equipment_Category DEFAULT (N'General') WITH VALUES;
IF COL_LENGTH(N'dbo.Equipment', N'SerialNumber') IS NULL
    ALTER TABLE dbo.Equipment ADD SerialNumber nvarchar(80) NULL;
IF COL_LENGTH(N'dbo.Equipment', N'AssetNumber') IS NULL
    ALTER TABLE dbo.Equipment ADD AssetNumber nvarchar(80) NULL;
");

        // Match the inventory foreign-key type to the existing Equipment key.
        // The deployed legacy database uses nvarchar(50), while a clean database
        // created by the current model uses nvarchar(20).
        migrationBuilder.Sql(@"
IF OBJECT_ID(N'dbo.InventoryItems', N'U') IS NULL
BEGIN
    DECLARE @equipmentIdType nvarchar(128);
    SELECT @equipmentIdType = CASE
        WHEN sqlType.name IN (N'nvarchar', N'nchar') AND equipmentColumn.max_length = -1 THEN sqlType.name + N'(max)'
        WHEN sqlType.name IN (N'nvarchar', N'nchar') THEN sqlType.name + N'(' + CONVERT(nvarchar(10), equipmentColumn.max_length / 2) + N')'
        WHEN sqlType.name IN (N'varchar', N'char') AND equipmentColumn.max_length = -1 THEN sqlType.name + N'(max)'
        WHEN sqlType.name IN (N'varchar', N'char') THEN sqlType.name + N'(' + CONVERT(nvarchar(10), equipmentColumn.max_length) + N')'
        ELSE sqlType.name
    END
    FROM sys.columns AS equipmentColumn
    INNER JOIN sys.types AS sqlType ON sqlType.user_type_id = equipmentColumn.user_type_id
    WHERE equipmentColumn.object_id = OBJECT_ID(N'dbo.Equipment') AND equipmentColumn.name = N'EquipmentId';
    SET @equipmentIdType = COALESCE(@equipmentIdType, N'nvarchar(20)');
    DECLARE @createInventorySql nvarchar(max) = N'
        CREATE TABLE dbo.InventoryItems
        (
            Id nvarchar(20) NOT NULL CONSTRAINT PK_InventoryItems PRIMARY KEY,
            EquipmentId ' + @equipmentIdType + N' NOT NULL,
            Quantity int NOT NULL CONSTRAINT DF_InventoryItems_Quantity DEFAULT (0),
            MinimumStockLevel int NOT NULL CONSTRAINT DF_InventoryItems_MinimumStockLevel DEFAULT (0),
            StorageLocation nvarchar(120) NOT NULL CONSTRAINT DF_InventoryItems_StorageLocation DEFAULT (N''''),
            Notes nvarchar(500) NOT NULL CONSTRAINT DF_InventoryItems_Notes DEFAULT (N''''),
            IsDeleted bit NOT NULL CONSTRAINT DF_InventoryItems_IsDeleted DEFAULT (0),
            CreatedAt datetime2 NOT NULL CONSTRAINT DF_InventoryItems_CreatedAt DEFAULT (SYSUTCDATETIME()),
            UpdatedAt datetime2 NOT NULL CONSTRAINT DF_InventoryItems_UpdatedAt DEFAULT (SYSUTCDATETIME()),
            DeletedAt datetime2 NULL,
            RowVersion rowversion NOT NULL,
            CONSTRAINT CK_InventoryItems_NonNegative CHECK (Quantity >= 0 AND MinimumStockLevel >= 0)
        );';
    EXEC sys.sp_executesql @createInventorySql;
END;
");

        migrationBuilder.Sql(@"
IF OBJECT_ID(N'dbo.InventoryTransactions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.InventoryTransactions
    (
        Id bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_InventoryTransactions PRIMARY KEY,
        InventoryItemId nvarchar(20) NOT NULL,
        ItemName nvarchar(120) NOT NULL,
        Type nvarchar(20) NOT NULL,
        Quantity int NOT NULL,
        TransactionDate datetime2 NOT NULL CONSTRAINT DF_InventoryTransactions_TransactionDate DEFAULT (SYSUTCDATETIME()),
        UserName nvarchar(100) NOT NULL CONSTRAINT DF_InventoryTransactions_UserName DEFAULT (N'System'),
        ReferenceNumber nvarchar(120) NOT NULL CONSTRAINT DF_InventoryTransactions_ReferenceNumber DEFAULT (N''),
        Purpose nvarchar(120) NOT NULL CONSTRAINT DF_InventoryTransactions_Purpose DEFAULT (N''),
        IssuedTo nvarchar(120) NOT NULL CONSTRAINT DF_InventoryTransactions_IssuedTo DEFAULT (N''),
        Remarks nvarchar(500) NOT NULL CONSTRAINT DF_InventoryTransactions_Remarks DEFAULT (N''),
        BalanceAfter int NOT NULL,
        CONSTRAINT CK_InventoryTransactions_PositiveQuantity CHECK (Quantity > 0 AND BalanceAfter >= 0)
    );
END;
");

        // Preserve rows from the legacy Inventory table when it has the known
        // legacy shape. This does not delete or alter that table.
        migrationBuilder.Sql(@"
IF OBJECT_ID(N'dbo.Inventory', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.Inventory', N'InventoryId') IS NOT NULL
   AND COL_LENGTH(N'dbo.Inventory', N'EquipmentId') IS NOT NULL
   AND COL_LENGTH(N'dbo.Inventory', N'TotalQuantity') IS NOT NULL
BEGIN
    EXEC sys.sp_executesql N'
        INSERT INTO dbo.InventoryItems (Id, EquipmentId, Quantity, MinimumStockLevel, StorageLocation, Notes, IsDeleted, CreatedAt, UpdatedAt)
        SELECT N''INV-'' + CONVERT(nvarchar(16), legacy.InventoryId), legacy.EquipmentId, ISNULL(legacy.TotalQuantity, 0), 0, N'''', N'''', 0, SYSUTCDATETIME(), SYSUTCDATETIME()
        FROM dbo.Inventory AS legacy
        INNER JOIN dbo.Equipment AS equipment ON equipment.EquipmentId = legacy.EquipmentId
        WHERE NOT EXISTS (SELECT 1 FROM dbo.InventoryItems AS currentItem WHERE currentItem.EquipmentId = legacy.EquipmentId AND currentItem.IsDeleted = 0)
          AND NOT EXISTS (SELECT 1 FROM dbo.InventoryItems AS currentItem WHERE currentItem.Id = N''INV-'' + CONVERT(nvarchar(16), legacy.InventoryId));';
END;
");

        migrationBuilder.Sql(@"
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_InventoryItems_EquipmentId_Active' AND object_id = OBJECT_ID(N'dbo.InventoryItems'))
    CREATE UNIQUE INDEX IX_InventoryItems_EquipmentId_Active ON dbo.InventoryItems(EquipmentId) WHERE IsDeleted = 0;
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_InventoryItems_Equipment_EquipmentId')
    ALTER TABLE dbo.InventoryItems ADD CONSTRAINT FK_InventoryItems_Equipment_EquipmentId FOREIGN KEY (EquipmentId) REFERENCES dbo.Equipment(EquipmentId) ON DELETE NO ACTION;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_InventoryTransactions_InventoryItemId_TransactionDate' AND object_id = OBJECT_ID(N'dbo.InventoryTransactions'))
    CREATE INDEX IX_InventoryTransactions_InventoryItemId_TransactionDate ON dbo.InventoryTransactions(InventoryItemId, TransactionDate);
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_InventoryTransactions_InventoryItems_InventoryItemId')
    ALTER TABLE dbo.InventoryTransactions ADD CONSTRAINT FK_InventoryTransactions_InventoryItems_InventoryItemId FOREIGN KEY (InventoryItemId) REFERENCES dbo.InventoryItems(Id) ON DELETE NO ACTION;
");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Do not remove live inventory data during rollback. The migration is
        // intentionally additive and can be rolled forward safely.
    }
}
