using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RMJHR_Gym_Management_System.Data;

#nullable disable

namespace RMJHR_Gym_Management_System.Migrations
{
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20260909120000_CorrectEquipmentRepairHistoryAttribution")]
    public partial class CorrectEquipmentRepairHistoryAttribution : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
DECLARE @EquipmentStaffId int = (
    SELECT CASE WHEN COUNT(*) = 1 THEN MAX([Id]) END
    FROM [Users]
    WHERE [IsActive] = 1 AND [Role] = N'equipment_inventory_staff'
);

UPDATE history
SET [CreatedBy] = N'Equipment & Inventory Staff',
    [CreatedByUserId] = COALESCE(@EquipmentStaffId, [CreatedByUserId])
FROM [EquipmentRepairHistory] history
LEFT JOIN [Users] linkedUser ON linkedUser.[Id] = history.[CreatedByUserId]
WHERE history.[CreatedBy] IN (N'Membership & Payments Staff', N'Payments & Membership Staff')
   OR linkedUser.[Role] IN (N'payments_membership_staff', N'Membership & Payments Staff', N'Payments & Membership Staff');
""");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
