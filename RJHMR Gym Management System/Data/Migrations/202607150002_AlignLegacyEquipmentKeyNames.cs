using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RMJHR_Gym_Management_System.Data;

#nullable disable

namespace RMJHR_Gym_Management_System.Data.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("202607150002_AlignLegacyEquipmentKeyNames")]
public partial class AlignLegacyEquipmentKeyNames : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(@"
IF OBJECT_ID(N'dbo.Equipment', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'dbo.Equipment', N'EquipmentId') IS NULL AND COL_LENGTH(N'dbo.Equipment', N'Id') IS NOT NULL
        EXEC sp_rename N'dbo.Equipment.Id', N'EquipmentId', N'COLUMN';
    IF COL_LENGTH(N'dbo.Equipment', N'EquipmentName') IS NULL AND COL_LENGTH(N'dbo.Equipment', N'Name') IS NOT NULL
        EXEC sp_rename N'dbo.Equipment.Name', N'EquipmentName', N'COLUMN';
END;
IF OBJECT_ID(N'dbo.EquipmentRepairHistory', N'U') IS NOT NULL
    IF COL_LENGTH(N'dbo.EquipmentRepairHistory', N'RepairHistoryId') IS NULL AND COL_LENGTH(N'dbo.EquipmentRepairHistory', N'Id') IS NOT NULL
        EXEC sp_rename N'dbo.EquipmentRepairHistory.Id', N'RepairHistoryId', N'COLUMN';
");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Key-column names are intentionally not reverted to avoid breaking existing data.
    }
}
