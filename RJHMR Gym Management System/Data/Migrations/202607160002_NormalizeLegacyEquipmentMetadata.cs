using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RJHMR_Gym_Management_System.Data;

#nullable disable

namespace RJHMR_Gym_Management_System.Data.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("202607160002_NormalizeLegacyEquipmentMetadata")]
public partial class NormalizeLegacyEquipmentMetadata : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Existing legacy rows may have NULLs in columns that the current
        // non-nullable EF model intentionally treats as empty text.
        migrationBuilder.Sql(@"
UPDATE dbo.Equipment
SET Category = COALESCE(Category, N'General'),
    Brand = COALESCE(Brand, N''),
    Model = COALESCE(Model, N''),
    Description = COALESCE(Description, N''),
    Status = COALESCE(Status, N'Active'),
    Location = COALESCE(Location, N''),
    Notes = COALESCE(Notes, N''),
    Image = COALESCE(Image, N''),
    SerialNumber = COALESCE(SerialNumber, N''),
    AssetNumber = COALESCE(AssetNumber, N'');
");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Do not restore NULLs into live records during rollback.
    }
}
