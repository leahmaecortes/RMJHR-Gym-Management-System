using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RJHMR_Gym_Management_System.Data;

#nullable disable

namespace RJHMR_Gym_Management_System.Data.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("202607300003_AlignMembershipHistoryKeyTypes")]
public partial class AlignMembershipHistoryKeyTypes : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF OBJECT_ID(N'dbo.Members', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.Members', N'CurrentMembershipId') IS NOT NULL
            BEGIN
                IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Members_MemberMemberships_CurrentMembershipId')
                    ALTER TABLE dbo.Members DROP CONSTRAINT FK_Members_MemberMemberships_CurrentMembershipId;

                IF EXISTS (
                    SELECT 1
                    FROM sys.columns
                    WHERE object_id = OBJECT_ID(N'dbo.Members')
                      AND name = N'CurrentMembershipId'
                      AND system_type_id <> TYPE_ID(N'bigint'))
                BEGIN
                    ALTER TABLE dbo.Members ALTER COLUMN CurrentMembershipId bigint NULL;
                END;
            END;
            IF OBJECT_ID(N'dbo.Members', N'U') IS NOT NULL
            BEGIN
                IF COL_LENGTH(N'dbo.Members', N'IsActive') IS NOT NULL AND NOT EXISTS (
                    SELECT 1 FROM sys.default_constraints dc
                    JOIN sys.columns c ON c.default_object_id = dc.object_id
                    WHERE c.object_id = OBJECT_ID(N'dbo.Members') AND c.name = N'IsActive')
                BEGIN
                    ALTER TABLE dbo.Members ADD CONSTRAINT DF_Members_IsActive DEFAULT (1) FOR IsActive;
                END;
            END;
            IF OBJECT_ID(N'dbo.MemberMemberships', N'U') IS NOT NULL
               AND OBJECT_ID(N'dbo.Members', N'U') IS NOT NULL
               AND COL_LENGTH(N'dbo.Members', N'CurrentMembershipId') IS NOT NULL
               AND NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Members_MemberMemberships_CurrentMembershipId')
            BEGIN
                ALTER TABLE dbo.Members WITH CHECK ADD CONSTRAINT FK_Members_MemberMemberships_CurrentMembershipId
                    FOREIGN KEY (CurrentMembershipId) REFERENCES dbo.MemberMemberships(Id);
            END;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF OBJECT_ID(N'dbo.Members', N'U') IS NOT NULL
            BEGIN
                IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Members_MemberMemberships_CurrentMembershipId')
                    ALTER TABLE dbo.Members DROP CONSTRAINT FK_Members_MemberMemberships_CurrentMembershipId;
            END;
            """);
    }
}

