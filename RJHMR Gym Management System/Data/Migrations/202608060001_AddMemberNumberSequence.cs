using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RJHMR_Gym_Management_System.Data;

#nullable disable

namespace RJHMR_Gym_Management_System.Data.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("202608060001_AddMemberNumberSequence")]
public partial class AddMemberNumberSequence : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            SET NOCOUNT ON;

            IF OBJECT_ID(N'dbo.MemberNumberSequence', N'U') IS NULL
            BEGIN
                CREATE TABLE dbo.MemberNumberSequence
                (
                    SequenceName nvarchar(50) NOT NULL CONSTRAINT PK_MemberNumberSequence PRIMARY KEY,
                    NextValue int NOT NULL
                );
            END;

            DECLARE @nextValue int =
            (
                SELECT ISNULL(MAX(TRY_CONVERT(int, SUBSTRING(MemberCode, 5, 4))), 0) + 1
                FROM dbo.Members
                WHERE MemberCode LIKE N'MBR-[0-9][0-9][0-9][0-9]'
            );

            MERGE dbo.MemberNumberSequence AS target
            USING (SELECT N'MemberCode' AS SequenceName, @nextValue AS NextValue) AS source
                ON target.SequenceName = source.SequenceName
            WHEN MATCHED THEN
                UPDATE SET NextValue = source.NextValue
            WHEN NOT MATCHED THEN
                INSERT (SequenceName, NextValue) VALUES (source.SequenceName, source.NextValue);
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF OBJECT_ID(N'dbo.MemberNumberSequence', N'U') IS NOT NULL
                DROP TABLE dbo.MemberNumberSequence;
            """);
    }
}
