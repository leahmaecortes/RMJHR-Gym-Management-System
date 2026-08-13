using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RMJHR_Gym_Management_System.Data;

#nullable disable

namespace RMJHR_Gym_Management_System.Data.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("202608080002_AddWalkInPaymentColumns")]
public partial class AddWalkInPaymentColumns : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            SET NOCOUNT ON;

            IF COL_LENGTH(N'dbo.Payments', N'CustomerName') IS NULL
                ALTER TABLE dbo.Payments ADD CustomerName nvarchar(100) NULL;

            IF COL_LENGTH(N'dbo.Payments', N'ContactNumber') IS NULL
                ALTER TABLE dbo.Payments ADD ContactNumber nvarchar(30) NULL;

            IF EXISTS
            (
                SELECT 1
                FROM sys.columns
                WHERE object_id = OBJECT_ID(N'dbo.Payments')
                  AND name = N'MemberId'
                  AND is_nullable = 0
            )
            BEGIN
                IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Payments_Members_MemberId')
                    ALTER TABLE dbo.Payments DROP CONSTRAINT FK_Payments_Members_MemberId;

                ALTER TABLE dbo.Payments ALTER COLUMN MemberId int NULL;

                ALTER TABLE dbo.Payments WITH CHECK ADD CONSTRAINT FK_Payments_Members_MemberId
                    FOREIGN KEY(MemberId) REFERENCES dbo.Members(Id);
            END;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF COL_LENGTH(N'dbo.Payments', N'ContactNumber') IS NOT NULL
                ALTER TABLE dbo.Payments DROP COLUMN ContactNumber;

            IF COL_LENGTH(N'dbo.Payments', N'CustomerName') IS NOT NULL
                ALTER TABLE dbo.Payments DROP COLUMN CustomerName;

            IF EXISTS
            (
                SELECT 1
                FROM sys.columns
                WHERE object_id = OBJECT_ID(N'dbo.Payments')
                  AND name = N'MemberId'
                  AND is_nullable = 1
            )
            AND NOT EXISTS (SELECT 1 FROM dbo.Payments WHERE MemberId IS NULL)
            BEGIN
                IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Payments_Members_MemberId')
                    ALTER TABLE dbo.Payments DROP CONSTRAINT FK_Payments_Members_MemberId;

                ALTER TABLE dbo.Payments ALTER COLUMN MemberId int NOT NULL;

                ALTER TABLE dbo.Payments WITH CHECK ADD CONSTRAINT FK_Payments_Members_MemberId
                    FOREIGN KEY(MemberId) REFERENCES dbo.Members(Id);
            END;
            """);
    }
}
