using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RMJHR_Gym_Management_System.Data;

#nullable disable

namespace RMJHR_Gym_Management_System.Data.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("202607150001_CreateEquipmentQuantitySchema")]
public partial class CreateEquipmentQuantitySchema : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // This migration is intentionally idempotent. It upgrades an existing
        // Equipment table in place and only creates missing objects/columns.
        migrationBuilder.Sql(@"
IF OBJECT_ID(N'dbo.Equipment', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Equipment
    (
        EquipmentId nvarchar(20) NOT NULL CONSTRAINT PK_Equipment PRIMARY KEY,
        EquipmentName nvarchar(120) NOT NULL,
        TotalQuantity int NOT NULL CONSTRAINT DF_Equipment_TotalQuantity DEFAULT (0),
        AvailableQuantity int NOT NULL CONSTRAINT DF_Equipment_AvailableQuantity DEFAULT (0),
        UnderRepairQuantity int NOT NULL CONSTRAINT DF_Equipment_UnderRepairQuantity DEFAULT (0),
        DamagedQuantity int NOT NULL CONSTRAINT DF_Equipment_DamagedQuantity DEFAULT (0),
        RowVersion rowversion NOT NULL,
        Brand nvarchar(max) NOT NULL CONSTRAINT DF_Equipment_Brand DEFAULT (N''),
        Model nvarchar(max) NOT NULL CONSTRAINT DF_Equipment_Model DEFAULT (N''),
        Description nvarchar(max) NOT NULL CONSTRAINT DF_Equipment_Description DEFAULT (N''),
        Status nvarchar(max) NOT NULL CONSTRAINT DF_Equipment_Status DEFAULT (N'Active'),
        PurchaseDate datetime2 NULL,
        Location nvarchar(max) NOT NULL CONSTRAINT DF_Equipment_Location DEFAULT (N''),
        Notes nvarchar(max) NOT NULL CONSTRAINT DF_Equipment_Notes DEFAULT (N''),
        Image nvarchar(max) NOT NULL CONSTRAINT DF_Equipment_Image DEFAULT (N'')
    );
END
ELSE
BEGIN
    IF COL_LENGTH(N'dbo.Equipment', N'EquipmentId') IS NULL AND COL_LENGTH(N'dbo.Equipment', N'Id') IS NOT NULL
        EXEC sp_rename N'dbo.Equipment.Id', N'EquipmentId', N'COLUMN';
    IF COL_LENGTH(N'dbo.Equipment', N'EquipmentName') IS NULL AND COL_LENGTH(N'dbo.Equipment', N'Name') IS NOT NULL
        EXEC sp_rename N'dbo.Equipment.Name', N'EquipmentName', N'COLUMN';

    IF COL_LENGTH(N'dbo.Equipment', N'EquipmentName') IS NULL
        ALTER TABLE dbo.Equipment ADD EquipmentName nvarchar(120) NULL;
    IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.Equipment') AND name = N'EquipmentName' AND is_nullable = 1)
    BEGIN
        UPDATE dbo.Equipment SET EquipmentName = N'' WHERE EquipmentName IS NULL;
        IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Equipment_EquipmentName' AND object_id = OBJECT_ID(N'dbo.Equipment'))
            DROP INDEX IX_Equipment_EquipmentName ON dbo.Equipment;
        ALTER TABLE dbo.Equipment ALTER COLUMN EquipmentName nvarchar(120) NOT NULL;
    END

    IF COL_LENGTH(N'dbo.Equipment', N'TotalQuantity') IS NULL
        ALTER TABLE dbo.Equipment ADD TotalQuantity int NOT NULL CONSTRAINT DF_Equipment_TotalQuantity DEFAULT (0) WITH VALUES;
    IF COL_LENGTH(N'dbo.Equipment', N'AvailableQuantity') IS NULL
        ALTER TABLE dbo.Equipment ADD AvailableQuantity int NOT NULL CONSTRAINT DF_Equipment_AvailableQuantity DEFAULT (0) WITH VALUES;
    IF COL_LENGTH(N'dbo.Equipment', N'UnderRepairQuantity') IS NULL
        ALTER TABLE dbo.Equipment ADD UnderRepairQuantity int NOT NULL CONSTRAINT DF_Equipment_UnderRepairQuantity DEFAULT (0) WITH VALUES;
    IF COL_LENGTH(N'dbo.Equipment', N'DamagedQuantity') IS NULL
        ALTER TABLE dbo.Equipment ADD DamagedQuantity int NOT NULL CONSTRAINT DF_Equipment_DamagedQuantity DEFAULT (0) WITH VALUES;
    IF COL_LENGTH(N'dbo.Equipment', N'RowVersion') IS NULL
        ALTER TABLE dbo.Equipment ADD RowVersion rowversion NOT NULL;

    -- Legacy columns are optional. Keep their data, but execute references to
    -- them dynamically so SQL Server does not compile absent column names.
    IF COL_LENGTH(N'dbo.Equipment', N'Quantity') IS NOT NULL
        EXEC sys.sp_executesql N'
            UPDATE dbo.Equipment
            SET TotalQuantity = Quantity, AvailableQuantity = Quantity
            WHERE TotalQuantity = 0 AND Quantity > 0';
    IF COL_LENGTH(N'dbo.Equipment', N'Condition') IS NOT NULL
        EXEC sys.sp_executesql N'
            UPDATE dbo.Equipment
            SET UnderRepairQuantity = TotalQuantity, AvailableQuantity = 0
            WHERE LOWER(ISNULL(CONVERT(nvarchar(100), Condition), N'''')) IN (N''needs repair'', N''under repair'', N''repair'');
            UPDATE dbo.Equipment
            SET DamagedQuantity = TotalQuantity, AvailableQuantity = 0
            WHERE LOWER(ISNULL(CONVERT(nvarchar(100), Condition), N'''')) IN (N''damaged'', N''damage'');
            UPDATE dbo.Equipment
            SET AvailableQuantity = TotalQuantity - UnderRepairQuantity - DamagedQuantity
            WHERE AvailableQuantity = 0 AND UnderRepairQuantity = 0 AND DamagedQuantity = 0';

    -- The prior migration lineage stored these quantities in dbo.Inventory.
    -- Copy them into the current Equipment aggregate before enforcing balance.
    IF OBJECT_ID(N'dbo.Inventory', N'U') IS NOT NULL
       AND COL_LENGTH(N'dbo.Inventory', N'EquipmentId') IS NOT NULL
       AND COL_LENGTH(N'dbo.Inventory', N'TotalQuantity') IS NOT NULL
       AND COL_LENGTH(N'dbo.Inventory', N'AvailableQuantity') IS NOT NULL
       AND COL_LENGTH(N'dbo.Inventory', N'NeedRepairQuantity') IS NOT NULL
       AND COL_LENGTH(N'dbo.Inventory', N'DamagedQuantity') IS NOT NULL
        EXEC sys.sp_executesql N'
            UPDATE equipment
            SET TotalQuantity = inventory.TotalQuantity,
                AvailableQuantity = inventory.AvailableQuantity,
                UnderRepairQuantity = inventory.NeedRepairQuantity,
                DamagedQuantity = inventory.DamagedQuantity
            FROM dbo.Equipment AS equipment
            INNER JOIN dbo.Inventory AS inventory ON inventory.EquipmentId = equipment.EquipmentId
            WHERE equipment.TotalQuantity = 0
              AND equipment.AvailableQuantity = 0
              AND equipment.UnderRepairQuantity = 0
              AND equipment.DamagedQuantity = 0';

    IF COL_LENGTH(N'dbo.Equipment', N'Brand') IS NULL ALTER TABLE dbo.Equipment ADD Brand nvarchar(max) NOT NULL CONSTRAINT DF_Equipment_Brand DEFAULT (N'') WITH VALUES;
    IF COL_LENGTH(N'dbo.Equipment', N'Model') IS NULL ALTER TABLE dbo.Equipment ADD Model nvarchar(max) NOT NULL CONSTRAINT DF_Equipment_Model DEFAULT (N'') WITH VALUES;
    IF COL_LENGTH(N'dbo.Equipment', N'Description') IS NULL ALTER TABLE dbo.Equipment ADD Description nvarchar(max) NOT NULL CONSTRAINT DF_Equipment_Description DEFAULT (N'') WITH VALUES;
    IF COL_LENGTH(N'dbo.Equipment', N'Status') IS NULL ALTER TABLE dbo.Equipment ADD Status nvarchar(max) NOT NULL CONSTRAINT DF_Equipment_Status DEFAULT (N'Active') WITH VALUES;
    IF COL_LENGTH(N'dbo.Equipment', N'PurchaseDate') IS NULL ALTER TABLE dbo.Equipment ADD PurchaseDate datetime2 NULL;
    IF COL_LENGTH(N'dbo.Equipment', N'Location') IS NULL ALTER TABLE dbo.Equipment ADD Location nvarchar(max) NOT NULL CONSTRAINT DF_Equipment_Location DEFAULT (N'') WITH VALUES;
    IF COL_LENGTH(N'dbo.Equipment', N'Notes') IS NULL ALTER TABLE dbo.Equipment ADD Notes nvarchar(max) NOT NULL CONSTRAINT DF_Equipment_Notes DEFAULT (N'') WITH VALUES;
    IF COL_LENGTH(N'dbo.Equipment', N'Image') IS NULL ALTER TABLE dbo.Equipment ADD Image nvarchar(max) NOT NULL CONSTRAINT DF_Equipment_Image DEFAULT (N'') WITH VALUES;
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Equipment_EquipmentName' AND object_id = OBJECT_ID(N'dbo.Equipment'))
   AND NOT EXISTS (SELECT EquipmentName FROM dbo.Equipment GROUP BY EquipmentName HAVING COUNT(*) > 1)
    CREATE UNIQUE INDEX IX_Equipment_EquipmentName ON dbo.Equipment(EquipmentName);
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Equipment_QuantityBalance')
    EXEC sys.sp_executesql N'ALTER TABLE dbo.Equipment ADD CONSTRAINT CK_Equipment_QuantityBalance CHECK (TotalQuantity >= 0 AND AvailableQuantity >= 0 AND UnderRepairQuantity >= 0 AND DamagedQuantity >= 0 AND TotalQuantity = AvailableQuantity + UnderRepairQuantity + DamagedQuantity)';

IF OBJECT_ID(N'dbo.EquipmentRepairHistory', N'U') IS NULL AND OBJECT_ID(N'dbo.RepairHistory', N'U') IS NOT NULL
    EXEC sp_rename N'dbo.RepairHistory', N'EquipmentRepairHistory';

IF OBJECT_ID(N'dbo.EquipmentRepairHistory', N'U') IS NULL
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
    DECLARE @createHistorySql nvarchar(max) = N'
        CREATE TABLE dbo.EquipmentRepairHistory
        (
            RepairHistoryId bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_EquipmentRepairHistory PRIMARY KEY,
            EquipmentId ' + @equipmentIdType + N' NOT NULL,
            ActionType nvarchar(30) NOT NULL,
            Quantity int NOT NULL,
            Remarks nvarchar(500) NOT NULL CONSTRAINT DF_EquipmentRepairHistory_Remarks DEFAULT (N''''),
            CreatedDate datetime2 NOT NULL CONSTRAINT DF_EquipmentRepairHistory_CreatedDate DEFAULT (SYSUTCDATETIME()),
            CreatedBy nvarchar(120) NOT NULL CONSTRAINT DF_EquipmentRepairHistory_CreatedBy DEFAULT (N''System'')
        );';
    EXEC sys.sp_executesql @createHistorySql;
END
ELSE
BEGIN
    IF COL_LENGTH(N'dbo.EquipmentRepairHistory', N'RepairHistoryId') IS NULL AND COL_LENGTH(N'dbo.EquipmentRepairHistory', N'Id') IS NOT NULL
        EXEC sp_rename N'dbo.EquipmentRepairHistory.Id', N'RepairHistoryId', N'COLUMN';

    DECLARE @equipmentIdTypeForHistory nvarchar(128);
    SELECT @equipmentIdTypeForHistory = CASE
        WHEN sqlType.name IN (N'nvarchar', N'nchar') AND equipmentColumn.max_length = -1 THEN sqlType.name + N'(max)'
        WHEN sqlType.name IN (N'nvarchar', N'nchar') THEN sqlType.name + N'(' + CONVERT(nvarchar(10), equipmentColumn.max_length / 2) + N')'
        WHEN sqlType.name IN (N'varchar', N'char') AND equipmentColumn.max_length = -1 THEN sqlType.name + N'(max)'
        WHEN sqlType.name IN (N'varchar', N'char') THEN sqlType.name + N'(' + CONVERT(nvarchar(10), equipmentColumn.max_length) + N')'
        ELSE sqlType.name
    END
    FROM sys.columns AS equipmentColumn
    INNER JOIN sys.types AS sqlType ON sqlType.user_type_id = equipmentColumn.user_type_id
    WHERE equipmentColumn.object_id = OBJECT_ID(N'dbo.Equipment') AND equipmentColumn.name = N'EquipmentId';
    SET @equipmentIdTypeForHistory = COALESCE(@equipmentIdTypeForHistory, N'nvarchar(20)');
    IF COL_LENGTH(N'dbo.EquipmentRepairHistory', N'EquipmentId') IS NULL
    BEGIN
        DECLARE @addEquipmentIdSql nvarchar(max) = N'ALTER TABLE dbo.EquipmentRepairHistory ADD EquipmentId ' + @equipmentIdTypeForHistory + N' NOT NULL CONSTRAINT DF_EquipmentRepairHistory_EquipmentId DEFAULT (N'''') WITH VALUES';
        EXEC sys.sp_executesql @addEquipmentIdSql;
    END
    IF EXISTS
    (
        SELECT 1
        FROM sys.columns AS historyColumn
        INNER JOIN sys.columns AS equipmentColumn ON equipmentColumn.object_id = OBJECT_ID(N'dbo.Equipment') AND equipmentColumn.name = N'EquipmentId'
        WHERE historyColumn.object_id = OBJECT_ID(N'dbo.EquipmentRepairHistory')
          AND historyColumn.name = N'EquipmentId'
          AND (historyColumn.system_type_id <> equipmentColumn.system_type_id OR historyColumn.max_length <> equipmentColumn.max_length)
    )
    BEGIN
        IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_EquipmentRepairHistory_EquipmentId_CreatedDate' AND object_id = OBJECT_ID(N'dbo.EquipmentRepairHistory'))
            DROP INDEX IX_EquipmentRepairHistory_EquipmentId_CreatedDate ON dbo.EquipmentRepairHistory;
        DECLARE @alterEquipmentIdSql nvarchar(max) = N'ALTER TABLE dbo.EquipmentRepairHistory ALTER COLUMN EquipmentId ' + @equipmentIdTypeForHistory + N' NOT NULL';
        EXEC sys.sp_executesql @alterEquipmentIdSql;
    END
END;
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_EquipmentRepairHistory_Equipment_EquipmentId')
    ALTER TABLE dbo.EquipmentRepairHistory ADD CONSTRAINT FK_EquipmentRepairHistory_Equipment_EquipmentId FOREIGN KEY (EquipmentId) REFERENCES dbo.Equipment(EquipmentId) ON DELETE CASCADE;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_EquipmentRepairHistory_EquipmentId_CreatedDate' AND object_id = OBJECT_ID(N'dbo.EquipmentRepairHistory'))
    CREATE INDEX IX_EquipmentRepairHistory_EquipmentId_CreatedDate ON dbo.EquipmentRepairHistory(EquipmentId, CreatedDate);
");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Existing production data must not be dropped by a rollback.
    }
}
