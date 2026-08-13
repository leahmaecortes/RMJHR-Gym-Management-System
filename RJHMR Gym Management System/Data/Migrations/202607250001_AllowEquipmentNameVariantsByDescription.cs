using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RMJHR_Gym_Management_System.Data;

#nullable disable

namespace RMJHR_Gym_Management_System.Data.Migrations;

/// <inheritdoc />
[DbContext(typeof(ApplicationDbContext))]
[Migration("202607250001_AllowEquipmentNameVariantsByDescription")]
public partial class AllowEquipmentNameVariantsByDescription : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
                IF EXISTS (
                    SELECT 1
                    FROM sys.indexes
                    WHERE name = N'IX_Equipment_EquipmentName'
                      AND object_id = OBJECT_ID(N'[dbo].[Equipment]')
                )
                BEGIN
                    DROP INDEX [IX_Equipment_EquipmentName] ON [dbo].[Equipment];
                END;

                IF NOT EXISTS (
                    SELECT 1
                    FROM sys.indexes
                    WHERE name = N'IX_Equipment_EquipmentName'
                      AND object_id = OBJECT_ID(N'[dbo].[Equipment]')
                )
                BEGIN
                    CREATE INDEX [IX_Equipment_EquipmentName] ON [dbo].[Equipment] ([EquipmentName]);
                END;
                """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
                IF EXISTS (
                    SELECT 1
                    FROM sys.indexes
                    WHERE name = N'IX_Equipment_EquipmentName'
                      AND object_id = OBJECT_ID(N'[dbo].[Equipment]')
                )
                BEGIN
                    DROP INDEX [IX_Equipment_EquipmentName] ON [dbo].[Equipment];
                END;

                IF NOT EXISTS (
                    SELECT [EquipmentName]
                    FROM [dbo].[Equipment]
                    GROUP BY [EquipmentName]
                    HAVING COUNT(*) > 1
                )
                BEGIN
                    CREATE UNIQUE INDEX [IX_Equipment_EquipmentName] ON [dbo].[Equipment] ([EquipmentName]);
                END
                ELSE
                BEGIN
                    CREATE INDEX [IX_Equipment_EquipmentName] ON [dbo].[Equipment] ([EquipmentName]);
                END;
                """);
    }
}
