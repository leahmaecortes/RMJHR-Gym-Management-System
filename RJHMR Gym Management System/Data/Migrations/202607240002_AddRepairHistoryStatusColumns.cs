using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RJHMR_Gym_Management_System.Data;

#nullable disable

namespace RJHMR_Gym_Management_System.Data.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("202607240002_AddRepairHistoryStatusColumns")]
public partial class AddRepairHistoryStatusColumns : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(@"
SET QUOTED_IDENTIFIER ON;

IF COL_LENGTH(N'dbo.EquipmentRepairHistory', N'EquipmentNameSnapshot') IS NULL
    ALTER TABLE dbo.EquipmentRepairHistory ADD EquipmentNameSnapshot nvarchar(120) NOT NULL CONSTRAINT DF_EquipmentRepairHistory_EquipmentNameSnapshot DEFAULT (N'') WITH VALUES;

IF COL_LENGTH(N'dbo.EquipmentRepairHistory', N'PreviousStatus') IS NULL
    ALTER TABLE dbo.EquipmentRepairHistory ADD PreviousStatus nvarchar(30) NOT NULL CONSTRAINT DF_EquipmentRepairHistory_PreviousStatus DEFAULT (N'') WITH VALUES;

IF COL_LENGTH(N'dbo.EquipmentRepairHistory', N'NewStatus') IS NULL
    ALTER TABLE dbo.EquipmentRepairHistory ADD NewStatus nvarchar(30) NOT NULL CONSTRAINT DF_EquipmentRepairHistory_NewStatus DEFAULT (N'') WITH VALUES;
");

        migrationBuilder.Sql(@"
SET QUOTED_IDENTIFIER ON;
UPDATE history
SET EquipmentNameSnapshot = equipment.EquipmentName
FROM dbo.EquipmentRepairHistory AS history
INNER JOIN dbo.Equipment AS equipment ON equipment.EquipmentId = history.EquipmentId
WHERE history.EquipmentNameSnapshot = N'';
");

        migrationBuilder.Sql(@"
SET QUOTED_IDENTIFIER ON;
UPDATE dbo.EquipmentRepairHistory
SET PreviousStatus = CASE ActionType
        WHEN N'Damaged' THEN N'Active'
        WHEN N'SentToRepair' THEN N'Damaged'
        WHEN N'Repaired' THEN N'Under Repair'
        WHEN N'Broken' THEN N'Under Repair'
        ELSE PreviousStatus
    END,
    NewStatus = CASE ActionType
        WHEN N'Damaged' THEN N'Damaged'
        WHEN N'SentToRepair' THEN N'Under Repair'
        WHEN N'Repaired' THEN N'Active'
        WHEN N'Broken' THEN N'Broken'
        ELSE NewStatus
    END
WHERE PreviousStatus = N'' OR NewStatus = N'';
");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Preserve repair-history data. These columns are required by the
        // current entity and are intentionally left in place on rollback.
    }
}
