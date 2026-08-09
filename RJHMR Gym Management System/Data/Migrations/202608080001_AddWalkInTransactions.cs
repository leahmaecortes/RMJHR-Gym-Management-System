using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RJHMR_Gym_Management_System.Data;

#nullable disable

namespace RJHMR_Gym_Management_System.Data.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("202608080001_AddWalkInTransactions")]
public partial class AddWalkInTransactions : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            SET NOCOUNT ON;

            IF OBJECT_ID(N'dbo.WalkInTransactions', N'U') IS NULL
            BEGIN
                CREATE TABLE dbo.WalkInTransactions
                (
                    Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_WalkInTransactions PRIMARY KEY,
                    PaymentId int NOT NULL,
                    MembershipTypeId int NOT NULL,
                    CustomerName nvarchar(100) NOT NULL,
                    ContactNumber nvarchar(30) NULL,
                    WalkInDate datetime2 NOT NULL,
                    WalkInPlanNameSnapshot nvarchar(100) NOT NULL,
                    PriceSnapshot decimal(18,2) NOT NULL,
                    AmountPaid decimal(18,2) NOT NULL,
                    CreatedAt datetime2 NOT NULL,
                    ProcessedByUserId nvarchar(100) NOT NULL,
                    CONSTRAINT FK_WalkInTransactions_Payments_PaymentId FOREIGN KEY (PaymentId) REFERENCES dbo.Payments(Id),
                    CONSTRAINT FK_WalkInTransactions_MembershipTypes_MembershipTypeId FOREIGN KEY (MembershipTypeId) REFERENCES dbo.MembershipTypes(Id)
                );
            END;

            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_WalkInTransactions_PaymentId' AND object_id = OBJECT_ID(N'dbo.WalkInTransactions'))
                CREATE UNIQUE INDEX IX_WalkInTransactions_PaymentId ON dbo.WalkInTransactions(PaymentId);

            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_WalkInTransactions_MembershipTypeId' AND object_id = OBJECT_ID(N'dbo.WalkInTransactions'))
                CREATE INDEX IX_WalkInTransactions_MembershipTypeId ON dbo.WalkInTransactions(MembershipTypeId);

            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_WalkInTransactions_WalkInDate' AND object_id = OBJECT_ID(N'dbo.WalkInTransactions'))
                CREATE INDEX IX_WalkInTransactions_WalkInDate ON dbo.WalkInTransactions(WalkInDate);
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF OBJECT_ID(N'dbo.WalkInTransactions', N'U') IS NOT NULL
                DROP TABLE dbo.WalkInTransactions;
            """);
    }
}
