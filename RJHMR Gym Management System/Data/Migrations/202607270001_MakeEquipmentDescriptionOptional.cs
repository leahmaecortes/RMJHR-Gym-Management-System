using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RJHMR_Gym_Management_System.Data;

#nullable disable

namespace RJHMR_Gym_Management_System.Data.Migrations;

/// <inheritdoc />
[DbContext(typeof(ApplicationDbContext))]
[Migration("202607270001_MakeEquipmentDescriptionOptional")]
public partial class MakeEquipmentDescriptionOptional : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF OBJECT_ID(N'dbo.Equipment', N'U') IS NOT NULL
               AND COL_LENGTH(N'dbo.Equipment', N'Description') IS NOT NULL
            BEGIN
                ALTER TABLE [dbo].[Equipment] ALTER COLUMN [Description] nvarchar(max) NULL;
            END;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF OBJECT_ID(N'dbo.Equipment', N'U') IS NOT NULL
               AND COL_LENGTH(N'dbo.Equipment', N'Description') IS NOT NULL
            BEGIN
                UPDATE [dbo].[Equipment]
                SET [Description] = N''
                WHERE [Description] IS NULL;

                ALTER TABLE [dbo].[Equipment] ALTER COLUMN [Description] nvarchar(max) NOT NULL;
            END;
            """);
    }
}
