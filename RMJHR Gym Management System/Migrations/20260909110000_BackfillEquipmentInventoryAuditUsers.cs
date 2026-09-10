using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RMJHR_Gym_Management_System.Data;

#nullable disable

namespace RMJHR_Gym_Management_System.Migrations
{
    /// <inheritdoc />
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20260909110000_BackfillEquipmentInventoryAuditUsers")]
    public partial class BackfillEquipmentInventoryAuditUsers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
DECLARE @SingleAdminId int = (
    SELECT CASE WHEN COUNT(*) = 1 THEN MAX([Id]) END
    FROM [Users]
    WHERE [IsActive] = 1 AND [Role] = N'Admin'
);

DECLARE @SingleEquipmentStaffId int = (
    SELECT CASE WHEN COUNT(*) = 1 THEN MAX([Id]) END
    FROM [Users]
    WHERE [IsActive] = 1 AND [Role] = N'equipment_inventory_staff'
);

UPDATE history
SET [CreatedByUserId] = matched.[Id]
FROM [EquipmentRepairHistory] history
CROSS APPLY (
    SELECT TOP (1) [Id]
    FROM [Users] users
    WHERE history.[CreatedBy] IN (users.[FullName], users.[Username], users.[Email])
    ORDER BY users.[Id]
) matched
WHERE history.[CreatedByUserId] IS NULL;

UPDATE [EquipmentRepairHistory]
SET [CreatedByUserId] = @SingleAdminId
WHERE [CreatedByUserId] IS NULL
    AND @SingleAdminId IS NOT NULL
    AND [CreatedBy] = N'Admin';

UPDATE [EquipmentRepairHistory]
SET [CreatedByUserId] = @SingleEquipmentStaffId
WHERE [CreatedByUserId] IS NULL
    AND @SingleEquipmentStaffId IS NOT NULL
    AND [CreatedBy] IN (N'Equipment & Inventory Staff', N'equipment_inventory_staff');

UPDATE header
SET [CreatedByUserId] = matched.[Id]
FROM [StockInHeaders] header
CROSS APPLY (
    SELECT TOP (1) [Id]
    FROM [Users] users
    WHERE header.[CreatedBy] IN (users.[FullName], users.[Username], users.[Email])
    ORDER BY users.[Id]
) matched
WHERE header.[CreatedByUserId] IS NULL;

UPDATE [StockInHeaders]
SET [CreatedByUserId] = @SingleAdminId
WHERE [CreatedByUserId] IS NULL
    AND @SingleAdminId IS NOT NULL
    AND [CreatedBy] = N'Admin';

UPDATE [StockInHeaders]
SET [CreatedByUserId] = @SingleEquipmentStaffId
WHERE [CreatedByUserId] IS NULL
    AND @SingleEquipmentStaffId IS NOT NULL
    AND [CreatedBy] IN (N'Equipment & Inventory Staff', N'equipment_inventory_staff');

UPDATE movement
SET [CreatedByUserId] = matched.[Id]
FROM [InventoryTransactions] movement
CROSS APPLY (
    SELECT TOP (1) [Id]
    FROM [Users] users
    WHERE movement.[UserName] IN (users.[FullName], users.[Username], users.[Email])
    ORDER BY users.[Id]
) matched
WHERE movement.[CreatedByUserId] IS NULL;

UPDATE [InventoryTransactions]
SET [CreatedByUserId] = @SingleAdminId
WHERE [CreatedByUserId] IS NULL
    AND @SingleAdminId IS NOT NULL
    AND [UserName] = N'Admin';

UPDATE [InventoryTransactions]
SET [CreatedByUserId] = @SingleEquipmentStaffId
WHERE [CreatedByUserId] IS NULL
    AND @SingleEquipmentStaffId IS NOT NULL
    AND [UserName] IN (N'Equipment & Inventory Staff', N'equipment_inventory_staff');
""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
