using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RMJHR_Gym_Management_System.Data;

#nullable disable

namespace RMJHR_Gym_Management_System.Data.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("202607160004_ExpandInventoryTransactionType")]
public partial class ExpandInventoryTransactionType : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // The adjustment workflow records "Exact Quantity Adjustment". Widen
        // the existing column without changing or deleting any transaction.
        migrationBuilder.Sql(@"
IF OBJECT_ID(N'dbo.InventoryTransactions', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.InventoryTransactions', N'Type') IS NOT NULL
BEGIN
    ALTER TABLE dbo.InventoryTransactions ALTER COLUMN Type nvarchar(40) NOT NULL;
END;
");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Never truncate an existing activity while rolling back. If a longer
        // activity type exists, leave the widened column in place.
        migrationBuilder.Sql(@"
IF OBJECT_ID(N'dbo.InventoryTransactions', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.InventoryTransactions', N'Type') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM dbo.InventoryTransactions WHERE LEN(Type) > 20)
BEGIN
    ALTER TABLE dbo.InventoryTransactions ALTER COLUMN Type nvarchar(20) NOT NULL;
END;
");
    }
}
