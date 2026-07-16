using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RJHMR_Gym_Management_System.Data;

#nullable disable

namespace RJHMR_Gym_Management_System.Data.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("202607160003_AllowZeroInitialInventoryTransactionQuantity")]
public partial class AllowZeroInitialInventoryTransactionQuantity : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // A zero-quantity inventory record is valid. Its Initial Stock activity
        // must also be able to record a zero movement without fabricating a unit.
        // This only changes a check constraint; existing rows and values remain intact.
        migrationBuilder.Sql(@"
IF OBJECT_ID(N'dbo.InventoryTransactions', N'U') IS NOT NULL
BEGIN
    IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_InventoryTransactions_PositiveQuantity' AND parent_object_id = OBJECT_ID(N'dbo.InventoryTransactions'))
        ALTER TABLE dbo.InventoryTransactions DROP CONSTRAINT CK_InventoryTransactions_PositiveQuantity;

    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_InventoryTransactions_NonNegativeQuantity' AND parent_object_id = OBJECT_ID(N'dbo.InventoryTransactions'))
        ALTER TABLE dbo.InventoryTransactions ADD CONSTRAINT CK_InventoryTransactions_NonNegativeQuantity CHECK (Quantity >= 0 AND BalanceAfter >= 0);
END;
");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Restore the previous constraint only when no zero-quantity activity
        // exists, so rollback never deletes or invalidates existing data.
        migrationBuilder.Sql(@"
IF OBJECT_ID(N'dbo.InventoryTransactions', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM dbo.InventoryTransactions WHERE Quantity = 0)
BEGIN
    IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_InventoryTransactions_NonNegativeQuantity' AND parent_object_id = OBJECT_ID(N'dbo.InventoryTransactions'))
        ALTER TABLE dbo.InventoryTransactions DROP CONSTRAINT CK_InventoryTransactions_NonNegativeQuantity;

    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_InventoryTransactions_PositiveQuantity' AND parent_object_id = OBJECT_ID(N'dbo.InventoryTransactions'))
        ALTER TABLE dbo.InventoryTransactions ADD CONSTRAINT CK_InventoryTransactions_PositiveQuantity CHECK (Quantity > 0 AND BalanceAfter >= 0);
END;
");
    }
}
