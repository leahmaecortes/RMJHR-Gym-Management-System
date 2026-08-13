using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RMJHR_Gym_Management_System.Data;

#nullable disable

namespace RMJHR_Gym_Management_System.Data.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("202608090001_AddGCashReferenceNumberToPayments")]
public partial class AddGCashReferenceNumberToPayments : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            SET NOCOUNT ON;
            SET QUOTED_IDENTIFIER ON;
            SET ANSI_NULLS ON;

            IF COL_LENGTH(N'dbo.Payments', N'GCashReferenceNumber') IS NULL
                ALTER TABLE dbo.Payments ADD GCashReferenceNumber nvarchar(80) NULL;

            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Payments_GCashReferenceNumber' AND object_id = OBJECT_ID(N'dbo.Payments'))
                EXEC(N'CREATE UNIQUE INDEX IX_Payments_GCashReferenceNumber ON dbo.Payments(GCashReferenceNumber) WHERE GCashReferenceNumber IS NOT NULL AND GCashReferenceNumber <> N'''';');
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Payments_GCashReferenceNumber' AND object_id = OBJECT_ID(N'dbo.Payments'))
                DROP INDEX IX_Payments_GCashReferenceNumber ON dbo.Payments;

            IF COL_LENGTH(N'dbo.Payments', N'GCashReferenceNumber') IS NOT NULL
                ALTER TABLE dbo.Payments DROP COLUMN GCashReferenceNumber;
            """);
    }
}
