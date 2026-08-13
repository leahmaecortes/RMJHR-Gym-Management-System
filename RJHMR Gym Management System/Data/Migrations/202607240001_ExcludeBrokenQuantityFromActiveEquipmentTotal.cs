using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RMJHR_Gym_Management_System.Data;

#nullable disable

namespace RMJHR_Gym_Management_System.Data.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("202607240001_ExcludeBrokenQuantityFromActiveEquipmentTotal")]
public partial class ExcludeBrokenQuantityFromActiveEquipmentTotal : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(@"
SET QUOTED_IDENTIFIER ON;
IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Equipment_QuantityBalance' AND parent_object_id = OBJECT_ID(N'dbo.Equipment'))
    ALTER TABLE dbo.Equipment DROP CONSTRAINT CK_Equipment_QuantityBalance;

UPDATE dbo.Equipment
SET TotalQuantity = TotalQuantity - BrokenQuantity
WHERE BrokenQuantity > 0
  AND TotalQuantity = AvailableQuantity + UnderRepairQuantity + DamagedQuantity + BrokenQuantity;

ALTER TABLE dbo.Equipment WITH CHECK ADD CONSTRAINT CK_Equipment_QuantityBalance
CHECK (
    TotalQuantity >= 0
    AND AvailableQuantity >= 0
    AND UnderRepairQuantity >= 0
    AND DamagedQuantity >= 0
    AND BrokenQuantity >= 0
    AND TotalQuantity = AvailableQuantity + UnderRepairQuantity + DamagedQuantity
);
");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(@"
SET QUOTED_IDENTIFIER ON;
IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Equipment_QuantityBalance' AND parent_object_id = OBJECT_ID(N'dbo.Equipment'))
    ALTER TABLE dbo.Equipment DROP CONSTRAINT CK_Equipment_QuantityBalance;

UPDATE dbo.Equipment
SET TotalQuantity = TotalQuantity + BrokenQuantity
WHERE BrokenQuantity > 0
  AND TotalQuantity = AvailableQuantity + UnderRepairQuantity + DamagedQuantity;

ALTER TABLE dbo.Equipment WITH CHECK ADD CONSTRAINT CK_Equipment_QuantityBalance
CHECK (
    TotalQuantity >= 0
    AND AvailableQuantity >= 0
    AND UnderRepairQuantity >= 0
    AND DamagedQuantity >= 0
    AND BrokenQuantity >= 0
    AND TotalQuantity = AvailableQuantity + UnderRepairQuantity + DamagedQuantity + BrokenQuantity
);
");
    }
}
