using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RJHMR_Gym_Management_System.Data;

#nullable disable

namespace RJHMR_Gym_Management_System.Data.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("202607240003_AddStockInDeliveries")]
public partial class AddStockInDeliveries : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(@"
IF OBJECT_ID(N'dbo.StockInHeaders', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.StockInHeaders
    (
        Id bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_StockInHeaders PRIMARY KEY,
        StockNumber nvarchar(30) NOT NULL,
        DeliveryDate datetime2 NOT NULL,
        Supplier nvarchar(120) NOT NULL CONSTRAINT DF_StockInHeaders_Supplier DEFAULT (N''),
        ReferenceNumber nvarchar(120) NOT NULL CONSTRAINT DF_StockInHeaders_ReferenceNumber DEFAULT (N''),
        Remarks nvarchar(500) NOT NULL CONSTRAINT DF_StockInHeaders_Remarks DEFAULT (N''),
        CreatedBy nvarchar(100) NOT NULL CONSTRAINT DF_StockInHeaders_CreatedBy DEFAULT (N'System'),
        CreatedDate datetime2 NOT NULL CONSTRAINT DF_StockInHeaders_CreatedDate DEFAULT (SYSUTCDATETIME()),
        LastUpdated datetime2 NOT NULL CONSTRAINT DF_StockInHeaders_LastUpdated DEFAULT (SYSUTCDATETIME()),
        Status nvarchar(30) NOT NULL CONSTRAINT DF_StockInHeaders_Status DEFAULT (N'Completed')
    );
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_StockInHeaders_StockNumber' AND object_id = OBJECT_ID(N'dbo.StockInHeaders'))
    CREATE UNIQUE INDEX IX_StockInHeaders_StockNumber ON dbo.StockInHeaders(StockNumber);

DECLARE @equipmentIdType nvarchar(128);
SELECT @equipmentIdType =
    typeInfo.name +
    CASE
        WHEN typeInfo.name IN (N'nvarchar', N'nchar') THEN N'(' + CASE WHEN equipmentColumn.max_length = -1 THEN N'max' ELSE CONVERT(nvarchar(10), equipmentColumn.max_length / 2) END + N')'
        WHEN typeInfo.name IN (N'varchar', N'char', N'varbinary', N'binary') THEN N'(' + CASE WHEN equipmentColumn.max_length = -1 THEN N'max' ELSE CONVERT(nvarchar(10), equipmentColumn.max_length) END + N')'
        WHEN typeInfo.name IN (N'decimal', N'numeric') THEN N'(' + CONVERT(nvarchar(10), equipmentColumn.precision) + N',' + CONVERT(nvarchar(10), equipmentColumn.scale) + N')'
        ELSE N''
    END
FROM sys.columns AS equipmentColumn
INNER JOIN sys.types AS typeInfo ON equipmentColumn.user_type_id = typeInfo.user_type_id
WHERE equipmentColumn.object_id = OBJECT_ID(N'dbo.Equipment')
  AND equipmentColumn.name = N'EquipmentId';

SET @equipmentIdType = ISNULL(@equipmentIdType, N'nvarchar(50)');

IF OBJECT_ID(N'dbo.StockInItems', N'U') IS NULL
BEGIN
    DECLARE @createStockInItemsSql nvarchar(max) = N'
    CREATE TABLE dbo.StockInItems
    (
        Id bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_StockInItems PRIMARY KEY,
        StockInHeaderId bigint NOT NULL,
        InventoryItemId nvarchar(20) NOT NULL,
        EquipmentId ' + @equipmentIdType + N' NOT NULL,
        EquipmentNameSnapshot nvarchar(120) NOT NULL,
        Quantity int NOT NULL,
        BalanceAfter int NOT NULL,
        CONSTRAINT CK_StockInItems_PositiveQuantity CHECK (Quantity > 0 AND BalanceAfter >= 0)
    );';
    EXEC sys.sp_executesql @createStockInItemsSql;
END;
ELSE
BEGIN
    DECLARE @dropStockInEquipmentForeignKeysSql nvarchar(max) = N'';
    SELECT @dropStockInEquipmentForeignKeysSql += N'ALTER TABLE dbo.StockInItems DROP CONSTRAINT ' + QUOTENAME(foreignKey.name) + N';'
    FROM sys.foreign_keys AS foreignKey
    INNER JOIN sys.foreign_key_columns AS foreignKeyColumn ON foreignKey.object_id = foreignKeyColumn.constraint_object_id
    INNER JOIN sys.columns AS parentColumn ON parentColumn.object_id = foreignKeyColumn.parent_object_id AND parentColumn.column_id = foreignKeyColumn.parent_column_id
    WHERE foreignKey.parent_object_id = OBJECT_ID(N'dbo.StockInItems')
      AND parentColumn.name IN (N'EquipmentId', N'Equipment_EquipmentId');

    IF @dropStockInEquipmentForeignKeysSql <> N''
        EXEC sys.sp_executesql @dropStockInEquipmentForeignKeysSql;

    DECLARE @dropStockInEquipmentIndexesSql nvarchar(max) = N'';
    SELECT @dropStockInEquipmentIndexesSql += N'DROP INDEX ' + QUOTENAME(indexes.name) + N' ON dbo.StockInItems;'
    FROM sys.indexes AS indexes
    WHERE indexes.object_id = OBJECT_ID(N'dbo.StockInItems')
      AND indexes.is_primary_key = 0
      AND indexes.is_unique_constraint = 0
      AND EXISTS
      (
          SELECT 1
          FROM sys.index_columns AS indexColumn
          INNER JOIN sys.columns AS indexedColumn ON indexedColumn.object_id = indexColumn.object_id AND indexedColumn.column_id = indexColumn.column_id
          WHERE indexColumn.object_id = indexes.object_id
            AND indexColumn.index_id = indexes.index_id
            AND indexedColumn.name IN (N'EquipmentId', N'Equipment_EquipmentId')
      );

    IF @dropStockInEquipmentIndexesSql <> N''
        EXEC sys.sp_executesql @dropStockInEquipmentIndexesSql;

    IF COL_LENGTH(N'dbo.StockInItems', N'EquipmentId') IS NULL
       AND COL_LENGTH(N'dbo.StockInItems', N'Equipment_EquipmentId') IS NOT NULL
    BEGIN
        EXEC sp_rename N'dbo.StockInItems.Equipment_EquipmentId', N'EquipmentId', N'COLUMN';
    END;

    IF COL_LENGTH(N'dbo.StockInItems', N'EquipmentId') IS NOT NULL
       AND COL_LENGTH(N'dbo.StockInItems', N'Equipment_EquipmentId') IS NOT NULL
    BEGIN
        EXEC(N'UPDATE dbo.StockInItems SET EquipmentId = Equipment_EquipmentId WHERE (EquipmentId IS NULL OR EquipmentId = N'''') AND Equipment_EquipmentId IS NOT NULL');
        ALTER TABLE dbo.StockInItems DROP COLUMN Equipment_EquipmentId;
    END;

    IF COL_LENGTH(N'dbo.StockInItems', N'EquipmentId') IS NULL
    BEGIN
        DECLARE @addEquipmentIdSql nvarchar(max) = N'ALTER TABLE dbo.StockInItems ADD EquipmentId ' + @equipmentIdType + N' NOT NULL CONSTRAINT DF_StockInItems_EquipmentId DEFAULT (N'''') WITH VALUES;';
        EXEC sys.sp_executesql @addEquipmentIdSql;
    END;

    DECLARE @alterEquipmentIdSql nvarchar(max) = N'ALTER TABLE dbo.StockInItems ALTER COLUMN EquipmentId ' + @equipmentIdType + N' NOT NULL;';
    EXEC sys.sp_executesql @alterEquipmentIdSql;
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_StockInItems_StockInHeaderId_InventoryItemId' AND object_id = OBJECT_ID(N'dbo.StockInItems'))
    CREATE UNIQUE INDEX IX_StockInItems_StockInHeaderId_InventoryItemId ON dbo.StockInItems(StockInHeaderId, InventoryItemId);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_StockInItems_InventoryItemId' AND object_id = OBJECT_ID(N'dbo.StockInItems'))
    CREATE INDEX IX_StockInItems_InventoryItemId ON dbo.StockInItems(InventoryItemId);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_StockInItems_EquipmentId' AND object_id = OBJECT_ID(N'dbo.StockInItems'))
    CREATE INDEX IX_StockInItems_EquipmentId ON dbo.StockInItems(EquipmentId);

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_StockInItems_StockInHeaders_StockInHeaderId')
    ALTER TABLE dbo.StockInItems ADD CONSTRAINT FK_StockInItems_StockInHeaders_StockInHeaderId FOREIGN KEY (StockInHeaderId) REFERENCES dbo.StockInHeaders(Id) ON DELETE CASCADE;

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_StockInItems_InventoryItems_InventoryItemId')
    ALTER TABLE dbo.StockInItems ADD CONSTRAINT FK_StockInItems_InventoryItems_InventoryItemId FOREIGN KEY (InventoryItemId) REFERENCES dbo.InventoryItems(Id) ON DELETE NO ACTION;

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_StockInItems_Equipment_EquipmentId')
    ALTER TABLE dbo.StockInItems ADD CONSTRAINT FK_StockInItems_Equipment_EquipmentId FOREIGN KEY (EquipmentId) REFERENCES dbo.Equipment(EquipmentId) ON DELETE NO ACTION;
");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(@"
IF OBJECT_ID(N'dbo.StockInItems', N'U') IS NOT NULL
    DROP TABLE dbo.StockInItems;

IF OBJECT_ID(N'dbo.StockInHeaders', N'U') IS NOT NULL
    DROP TABLE dbo.StockInHeaders;
");
    }
}
