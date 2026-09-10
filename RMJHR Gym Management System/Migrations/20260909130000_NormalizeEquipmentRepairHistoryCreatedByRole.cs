using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RMJHR_Gym_Management_System.Data;

#nullable disable

namespace RMJHR_Gym_Management_System.Migrations
{
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20260909130000_NormalizeEquipmentRepairHistoryCreatedByRole")]
    public partial class NormalizeEquipmentRepairHistoryCreatedByRole : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
UPDATE history
SET [CreatedBy] = CASE
    WHEN users.[Role] = N'Admin' OR history.[CreatedBy] = N'Admin' THEN N'Admin'
    ELSE N'Equipment and Inventory Staff'
END
FROM [EquipmentRepairHistory] history
LEFT JOIN [Users] users ON users.[Id] = history.[CreatedByUserId];

UPDATE [EquipmentRepairHistory]
SET [CreatedBy] = N'Equipment and Inventory Staff'
WHERE [CreatedBy] <> N'Admin' OR [CreatedBy] IS NULL;
""");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
