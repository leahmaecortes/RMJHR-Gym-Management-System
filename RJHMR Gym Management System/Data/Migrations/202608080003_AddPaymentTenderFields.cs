using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RMJHR_Gym_Management_System.Data;

#nullable disable

namespace RMJHR_Gym_Management_System.Data.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("202608080003_AddPaymentTenderFields")]
public partial class AddPaymentTenderFields : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            SET NOCOUNT ON;

            IF COL_LENGTH(N'dbo.Payments', N'CashReceived') IS NULL
                ALTER TABLE dbo.Payments ADD CashReceived decimal(18,2) NOT NULL CONSTRAINT DF_Payments_CashReceived DEFAULT (0) WITH VALUES;

            IF COL_LENGTH(N'dbo.Payments', N'ChangeAmount') IS NULL
                ALTER TABLE dbo.Payments ADD ChangeAmount decimal(18,2) NOT NULL CONSTRAINT DF_Payments_ChangeAmount DEFAULT (0) WITH VALUES;

            EXEC(N'
                UPDATE dbo.Payments
                SET CashReceived = Amount,
                    ChangeAmount = 0
                WHERE CashReceived = 0
                  AND Amount > 0;
            ');
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF COL_LENGTH(N'dbo.Payments', N'ChangeAmount') IS NOT NULL
                ALTER TABLE dbo.Payments DROP COLUMN ChangeAmount;

            IF COL_LENGTH(N'dbo.Payments', N'CashReceived') IS NOT NULL
                ALTER TABLE dbo.Payments DROP COLUMN CashReceived;
            """);
    }
}
