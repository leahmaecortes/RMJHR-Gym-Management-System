using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RJHMR_Gym_Management_System.Data;

#nullable disable

namespace RJHMR_Gym_Management_System.Data.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("202607230001_AddBrokenEquipmentStatus")]
public partial class AddBrokenEquipmentStatus : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(@"
SET QUOTED_IDENTIFIER ON;
IF COL_LENGTH(N'dbo.Equipment', N'BrokenQuantity') IS NULL
    ALTER TABLE dbo.Equipment ADD BrokenQuantity int NOT NULL CONSTRAINT DF_Equipment_BrokenQuantity DEFAULT (0) WITH VALUES;
");

        migrationBuilder.Sql(@"
SET QUOTED_IDENTIFIER ON;
IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Equipment_QuantityBalance' AND parent_object_id = OBJECT_ID(N'dbo.Equipment'))
    ALTER TABLE dbo.Equipment DROP CONSTRAINT CK_Equipment_QuantityBalance;
");

        migrationBuilder.Sql(@"
SET QUOTED_IDENTIFIER ON;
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

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(@"
SET QUOTED_IDENTIFIER ON;
IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Equipment_QuantityBalance' AND parent_object_id = OBJECT_ID(N'dbo.Equipment'))
    ALTER TABLE dbo.Equipment DROP CONSTRAINT CK_Equipment_QuantityBalance;
");

        migrationBuilder.Sql(@"
SET QUOTED_IDENTIFIER ON;
IF COL_LENGTH(N'dbo.Equipment', N'BrokenQuantity') IS NOT NULL
BEGIN
    DECLARE @defaultConstraint sysname;
    SELECT @defaultConstraint = dc.name
    FROM sys.default_constraints dc
    JOIN sys.columns c ON c.default_object_id = dc.object_id
    WHERE dc.parent_object_id = OBJECT_ID(N'dbo.Equipment') AND c.name = N'BrokenQuantity';
    IF @defaultConstraint IS NOT NULL EXEC(N'ALTER TABLE dbo.Equipment DROP CONSTRAINT [' + @defaultConstraint + N']');
    ALTER TABLE dbo.Equipment DROP COLUMN BrokenQuantity;
END;
");

        migrationBuilder.Sql(@"
SET QUOTED_IDENTIFIER ON;
ALTER TABLE dbo.Equipment WITH CHECK ADD CONSTRAINT CK_Equipment_QuantityBalance
CHECK (
    TotalQuantity >= 0
    AND AvailableQuantity >= 0
    AND UnderRepairQuantity >= 0
    AND DamagedQuantity >= 0
    AND TotalQuantity = AvailableQuantity + UnderRepairQuantity + DamagedQuantity
);
");
    }
}
