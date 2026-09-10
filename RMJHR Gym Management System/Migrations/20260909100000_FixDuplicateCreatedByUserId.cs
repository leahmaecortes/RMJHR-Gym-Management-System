using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RMJHR_Gym_Management_System.Data;

#nullable disable

namespace RMJHR_Gym_Management_System.Migrations
{
    /// <inheritdoc />
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20260909100000_FixDuplicateCreatedByUserId")]
    public partial class FixDuplicateCreatedByUserId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
IF COL_LENGTH(N'dbo.StockInHeaders', N'CreatedByUserId') IS NULL
BEGIN
    ALTER TABLE [StockInHeaders] ADD [CreatedByUserId] int NULL;
END
ELSE IF EXISTS (
    SELECT 1
    FROM sys.columns columns
    JOIN sys.types types ON columns.user_type_id = types.user_type_id
    WHERE columns.object_id = OBJECT_ID(N'dbo.StockInHeaders')
        AND columns.name = N'CreatedByUserId'
        AND types.name <> N'int')
BEGIN
    IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_StockInHeaders_CreatedByUserId' AND object_id = OBJECT_ID(N'dbo.StockInHeaders'))
        DROP INDEX [IX_StockInHeaders_CreatedByUserId] ON [StockInHeaders];

    ALTER TABLE [StockInHeaders] ADD [CreatedByUserId_Int] int NULL;

    EXEC sp_executesql N'
        UPDATE header
        SET [CreatedByUserId_Int] = COALESCE(TRY_CONVERT(int, header.[CreatedByUserId]), matched.Id)
        FROM [StockInHeaders] header
        OUTER APPLY (
            SELECT TOP (1) [Id]
            FROM [Users] users
            WHERE header.[CreatedByUserId] IN (users.[FullName], users.[Username], users.[Email])
                OR header.[CreatedBy] IN (users.[FullName], users.[Username], users.[Email])
            ORDER BY users.[Id]
        ) matched;';

    ALTER TABLE [StockInHeaders] DROP COLUMN [CreatedByUserId];
    EXEC sp_rename N'[StockInHeaders].[CreatedByUserId_Int]', N'CreatedByUserId', N'COLUMN';
END

IF COL_LENGTH(N'dbo.InventoryTransactions', N'CreatedByUserId') IS NULL
    ALTER TABLE [InventoryTransactions] ADD [CreatedByUserId] int NULL;

IF COL_LENGTH(N'dbo.InventoryTransactions', N'UserId') IS NOT NULL
BEGIN
    EXEC sp_executesql N'
        UPDATE movement
        SET [CreatedByUserId] = COALESCE(movement.[CreatedByUserId], TRY_CONVERT(int, movement.[UserId]), matched.Id)
        FROM [InventoryTransactions] movement
        OUTER APPLY (
            SELECT TOP (1) [Id]
            FROM [Users] users
            WHERE movement.[UserId] IN (users.[FullName], users.[Username], users.[Email])
                OR movement.[UserName] IN (users.[FullName], users.[Username], users.[Email])
            ORDER BY users.[Id]
        ) matched
        WHERE movement.[CreatedByUserId] IS NULL;';

    ALTER TABLE [InventoryTransactions] DROP COLUMN [UserId];
END

IF COL_LENGTH(N'dbo.EquipmentRepairHistory', N'CreatedByUserId') IS NULL
BEGIN
    ALTER TABLE [EquipmentRepairHistory] ADD [CreatedByUserId] int NULL;
END
ELSE IF EXISTS (
    SELECT 1
    FROM sys.columns columns
    JOIN sys.types types ON columns.user_type_id = types.user_type_id
    WHERE columns.object_id = OBJECT_ID(N'dbo.EquipmentRepairHistory')
        AND columns.name = N'CreatedByUserId'
        AND types.name <> N'int')
BEGIN
    IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_EquipmentRepairHistory_CreatedByUserId' AND object_id = OBJECT_ID(N'dbo.EquipmentRepairHistory'))
        DROP INDEX [IX_EquipmentRepairHistory_CreatedByUserId] ON [EquipmentRepairHistory];

    ALTER TABLE [EquipmentRepairHistory] ADD [CreatedByUserId_Int] int NULL;

    EXEC sp_executesql N'
        UPDATE history
        SET [CreatedByUserId_Int] = COALESCE(TRY_CONVERT(int, history.[CreatedByUserId]), matched.Id)
        FROM [EquipmentRepairHistory] history
        OUTER APPLY (
            SELECT TOP (1) [Id]
            FROM [Users] users
            WHERE history.[CreatedByUserId] IN (users.[FullName], users.[Username], users.[Email])
                OR history.[CreatedBy] IN (users.[FullName], users.[Username], users.[Email])
            ORDER BY users.[Id]
        ) matched;';

    ALTER TABLE [EquipmentRepairHistory] DROP COLUMN [CreatedByUserId];
    EXEC sp_rename N'[EquipmentRepairHistory].[CreatedByUserId_Int]', N'CreatedByUserId', N'COLUMN';
END
""");

            migrationBuilder.Sql("""
UPDATE [EquipmentRepairHistory]
SET [CreatedBy] = N'Equipment & Inventory Staff'
WHERE [CreatedBy] = N'Payments & Membership Staff';

UPDATE [StockInHeaders]
SET [CreatedBy] = N'Membership & Payments Staff'
WHERE [CreatedBy] = N'Payments & Membership Staff';

UPDATE [InventoryTransactions]
SET [UserName] = N'Membership & Payments Staff'
WHERE [UserName] = N'Payments & Membership Staff';

UPDATE history
SET CreatedByUserId = matched.Id
FROM [EquipmentRepairHistory] history
CROSS APPLY (
    SELECT TOP (1) [Id]
    FROM [Users] users
    WHERE history.[CreatedBy] IN (users.[FullName], users.[Username], users.[Email])
    ORDER BY users.[Id]
) matched
WHERE history.CreatedByUserId IS NULL;

UPDATE header
SET CreatedByUserId = matched.Id
FROM [StockInHeaders] header
CROSS APPLY (
    SELECT TOP (1) [Id]
    FROM [Users] users
    WHERE header.[CreatedBy] IN (users.[FullName], users.[Username], users.[Email])
    ORDER BY users.[Id]
) matched
WHERE header.CreatedByUserId IS NULL;

UPDATE movement
SET CreatedByUserId = matched.Id
FROM [InventoryTransactions] movement
CROSS APPLY (
    SELECT TOP (1) [Id]
    FROM [Users] users
    WHERE movement.[UserName] IN (users.[FullName], users.[Username], users.[Email])
    ORDER BY users.[Id]
) matched
WHERE movement.CreatedByUserId IS NULL;
""");

            migrationBuilder.Sql("""
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_StockInHeaders_CreatedByUserId' AND object_id = OBJECT_ID(N'dbo.StockInHeaders'))
    CREATE INDEX [IX_StockInHeaders_CreatedByUserId] ON [StockInHeaders] ([CreatedByUserId]);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_InventoryTransactions_CreatedByUserId' AND object_id = OBJECT_ID(N'dbo.InventoryTransactions'))
    CREATE INDEX [IX_InventoryTransactions_CreatedByUserId] ON [InventoryTransactions] ([CreatedByUserId]);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_EquipmentRepairHistory_CreatedByUserId' AND object_id = OBJECT_ID(N'dbo.EquipmentRepairHistory'))
    CREATE INDEX [IX_EquipmentRepairHistory_CreatedByUserId] ON [EquipmentRepairHistory] ([CreatedByUserId]);

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_EquipmentRepairHistory_Users_CreatedByUserId')
    ALTER TABLE [EquipmentRepairHistory] ADD CONSTRAINT [FK_EquipmentRepairHistory_Users_CreatedByUserId]
        FOREIGN KEY ([CreatedByUserId]) REFERENCES [Users] ([Id]) ON DELETE SET NULL;

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_InventoryTransactions_Users_CreatedByUserId')
    ALTER TABLE [InventoryTransactions] ADD CONSTRAINT [FK_InventoryTransactions_Users_CreatedByUserId]
        FOREIGN KEY ([CreatedByUserId]) REFERENCES [Users] ([Id]) ON DELETE SET NULL;

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_StockInHeaders_Users_CreatedByUserId')
    ALTER TABLE [StockInHeaders] ADD CONSTRAINT [FK_StockInHeaders_Users_CreatedByUserId]
        FOREIGN KEY ([CreatedByUserId]) REFERENCES [Users] ([Id]) ON DELETE SET NULL;
""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_EquipmentRepairHistory_Users_CreatedByUserId')
    ALTER TABLE [EquipmentRepairHistory] DROP CONSTRAINT [FK_EquipmentRepairHistory_Users_CreatedByUserId];

IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_InventoryTransactions_Users_CreatedByUserId')
    ALTER TABLE [InventoryTransactions] DROP CONSTRAINT [FK_InventoryTransactions_Users_CreatedByUserId];

IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_StockInHeaders_Users_CreatedByUserId')
    ALTER TABLE [StockInHeaders] DROP CONSTRAINT [FK_StockInHeaders_Users_CreatedByUserId];

IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_StockInHeaders_CreatedByUserId' AND object_id = OBJECT_ID(N'dbo.StockInHeaders'))
    DROP INDEX [IX_StockInHeaders_CreatedByUserId] ON [StockInHeaders];

IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_InventoryTransactions_CreatedByUserId' AND object_id = OBJECT_ID(N'dbo.InventoryTransactions'))
    DROP INDEX [IX_InventoryTransactions_CreatedByUserId] ON [InventoryTransactions];

IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_EquipmentRepairHistory_CreatedByUserId' AND object_id = OBJECT_ID(N'dbo.EquipmentRepairHistory'))
    DROP INDEX [IX_EquipmentRepairHistory_CreatedByUserId] ON [EquipmentRepairHistory];

IF COL_LENGTH(N'dbo.StockInHeaders', N'CreatedByUserId') IS NOT NULL
    ALTER TABLE [StockInHeaders] DROP COLUMN [CreatedByUserId];

IF COL_LENGTH(N'dbo.InventoryTransactions', N'CreatedByUserId') IS NOT NULL
    ALTER TABLE [InventoryTransactions] DROP COLUMN [CreatedByUserId];

IF COL_LENGTH(N'dbo.EquipmentRepairHistory', N'CreatedByUserId') IS NOT NULL
    ALTER TABLE [EquipmentRepairHistory] DROP COLUMN [CreatedByUserId];
""");
        }
    }
}
