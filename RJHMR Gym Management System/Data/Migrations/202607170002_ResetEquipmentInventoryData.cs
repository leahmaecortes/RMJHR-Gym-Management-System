using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RJHMR_Gym_Management_System.Data;

#nullable disable

namespace RJHMR_Gym_Management_System.Data.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("202607170002_ResetEquipmentInventoryData")]
public partial class ResetEquipmentInventoryData : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Remove only Equipment/Inventory demo state. No unrelated module is touched.
        migrationBuilder.Sql(@"
DELETE FROM dbo.InventoryTransactions;
DELETE FROM dbo.InventoryItems;
DELETE FROM dbo.EquipmentRepairHistory;
DELETE FROM dbo.Equipment;

IF OBJECT_ID(N'dbo.Inventory', N'U') IS NOT NULL
    DELETE FROM dbo.Inventory;

DELETE FROM dbo.EquipmentCategories WHERE CategoryId NOT IN (1,2,3,4,5,6,7,8,9);

UPDATE dbo.EquipmentCategories SET CategoryName=N'Cardio Equipment', IsActive=1, IsDeleted=0 WHERE CategoryId=1;
UPDATE dbo.EquipmentCategories SET CategoryName=N'Strength Equipment', IsActive=1, IsDeleted=0 WHERE CategoryId=2;
UPDATE dbo.EquipmentCategories SET CategoryName=N'Free Weights', IsActive=1, IsDeleted=0 WHERE CategoryId=3;
UPDATE dbo.EquipmentCategories SET CategoryName=N'Benches', IsActive=1, IsDeleted=0 WHERE CategoryId=4;
UPDATE dbo.EquipmentCategories SET CategoryName=N'Functional Training Equipment', IsActive=1, IsDeleted=0 WHERE CategoryId=5;
UPDATE dbo.EquipmentCategories SET CategoryName=N'Resistance Equipment', IsActive=1, IsDeleted=0 WHERE CategoryId=6;
UPDATE dbo.EquipmentCategories SET CategoryName=N'Gym Accessories', IsActive=1, IsDeleted=0 WHERE CategoryId=7;

SET IDENTITY_INSERT dbo.EquipmentCategories ON;
IF NOT EXISTS (SELECT 1 FROM dbo.EquipmentCategories WHERE CategoryId=8)
    INSERT dbo.EquipmentCategories(CategoryId,CategoryName,IsActive,IsDeleted) VALUES(8,N'Recovery Equipment',1,0);
IF NOT EXISTS (SELECT 1 FROM dbo.EquipmentCategories WHERE CategoryId=9)
    INSERT dbo.EquipmentCategories(CategoryId,CategoryName,IsActive,IsDeleted) VALUES(9,N'Storage Equipment',1,0);
SET IDENTITY_INSERT dbo.EquipmentCategories OFF;
UPDATE dbo.EquipmentCategories SET CategoryName=N'Recovery Equipment', IsActive=1, IsDeleted=0 WHERE CategoryId=8;
UPDATE dbo.EquipmentCategories SET CategoryName=N'Storage Equipment', IsActive=1, IsDeleted=0 WHERE CategoryId=9;
");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Demo records are intentionally not recreated on rollback.
    }
}
