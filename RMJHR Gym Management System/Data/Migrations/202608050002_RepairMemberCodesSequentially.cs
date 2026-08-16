using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RMJHR_Gym_Management_System.Data;

#nullable disable

namespace RMJHR_Gym_Management_System.Data.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("202608050002_RepairMemberCodesSequentially")]
public partial class RepairMemberCodesSequentially : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            SET QUOTED_IDENTIFIER ON;
            SET ANSI_NULLS ON;
            SET ANSI_PADDING ON;
            SET ANSI_WARNINGS ON;
            SET ARITHABORT ON;
            SET CONCAT_NULL_YIELDS_NULL ON;
            SET NUMERIC_ROUNDABORT OFF;

            IF OBJECT_ID(N'dbo.Members', N'U') IS NOT NULL
            BEGIN
                ;WITH OrderedMembers AS
                (
                    SELECT
                        Id,
                        ROW_NUMBER() OVER (ORDER BY Id) AS NewMemberNumber
                    FROM dbo.Members
                )
                UPDATE dbo.Members
                SET MemberCode = CONCAT(N'TMP-', CONVERT(nvarchar(36), NEWID()))
                WHERE Id IN (SELECT Id FROM OrderedMembers);

                ;WITH OrderedMembers AS
                (
                    SELECT
                        Id,
                        ROW_NUMBER() OVER (ORDER BY Id) AS NewMemberNumber
                    FROM dbo.Members
                )
                UPDATE member
                SET MemberCode = CONCAT(N'MBR-', RIGHT(N'0000' + CONVERT(varchar(10), ordered.NewMemberNumber), 4))
                FROM dbo.Members member
                INNER JOIN OrderedMembers ordered ON ordered.Id = member.Id;

                IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Members_MemberCode_Format')
                    ALTER TABLE dbo.Members DROP CONSTRAINT CK_Members_MemberCode_Format;

                ALTER TABLE dbo.Members WITH CHECK ADD CONSTRAINT CK_Members_MemberCode_Format CHECK ([MemberCode] LIKE N'MBR-[0-9][0-9][0-9][0-9]');
            END;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            SET QUOTED_IDENTIFIER ON;
            SET ANSI_NULLS ON;
            SET ANSI_PADDING ON;
            SET ANSI_WARNINGS ON;
            SET ARITHABORT ON;
            SET CONCAT_NULL_YIELDS_NULL ON;
            SET NUMERIC_ROUNDABORT OFF;

            IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Members_MemberCode_Format')
                ALTER TABLE dbo.Members DROP CONSTRAINT CK_Members_MemberCode_Format;
            """);
    }
}
