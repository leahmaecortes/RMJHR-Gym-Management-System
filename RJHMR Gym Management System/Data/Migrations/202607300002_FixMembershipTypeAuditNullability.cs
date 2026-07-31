using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RJHMR_Gym_Management_System.Data;

#nullable disable

namespace RJHMR_Gym_Management_System.Data.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("202607300002_FixMembershipTypeAuditNullability")]
public partial class FixMembershipTypeAuditNullability : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF OBJECT_ID(N'dbo.MembershipTypes', N'U') IS NOT NULL
            BEGIN
                UPDATE dbo.MembershipTypes
                SET UpdatedByUserId = COALESCE(NULLIF(UpdatedByUserId, N''), CreatedByUserId, N'System')
                WHERE UpdatedByUserId IS NULL OR UpdatedByUserId = N'';

                IF COL_LENGTH(N'dbo.MembershipTypes', N'CreatedByUserId') IS NOT NULL
                    ALTER TABLE dbo.MembershipTypes ALTER COLUMN CreatedByUserId nvarchar(100) NULL;

                IF COL_LENGTH(N'dbo.MembershipTypes', N'UpdatedByUserId') IS NOT NULL
                    ALTER TABLE dbo.MembershipTypes ALTER COLUMN UpdatedByUserId nvarchar(100) NULL;
            END;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF OBJECT_ID(N'dbo.MembershipTypes', N'U') IS NOT NULL
            BEGIN
                UPDATE dbo.MembershipTypes
                SET CreatedByUserId = COALESCE(NULLIF(CreatedByUserId, N''), N'System'),
                    UpdatedByUserId = COALESCE(NULLIF(UpdatedByUserId, N''), CreatedByUserId, N'System')
                WHERE CreatedByUserId IS NULL OR UpdatedByUserId IS NULL;

                IF COL_LENGTH(N'dbo.MembershipTypes', N'CreatedByUserId') IS NOT NULL
                    ALTER TABLE dbo.MembershipTypes ALTER COLUMN CreatedByUserId nvarchar(100) NOT NULL;

                IF COL_LENGTH(N'dbo.MembershipTypes', N'UpdatedByUserId') IS NOT NULL
                    ALTER TABLE dbo.MembershipTypes ALTER COLUMN UpdatedByUserId nvarchar(100) NOT NULL;
            END;
            """);
    }
}
