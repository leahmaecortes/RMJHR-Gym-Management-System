using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RMJHR_Gym_Management_System.Data;

#nullable disable

namespace RMJHR_Gym_Management_System.Migrations
{
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20260910110000_CorrectMemberCreatedByRole")]
    public partial class CorrectMemberCreatedByRole : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
UPDATE memberships
SET [CreatedByUserId] = N'Membership and Payments Staff'
FROM [MemberMemberships] memberships
WHERE [CreatedByUserId] IN (N'Equipment and Inventory Staff', N'Equipment & Inventory Staff', N'equipment_inventory_staff');

UPDATE payments
SET [ProcessedByUserId] = N'Membership and Payments Staff'
FROM [Payments] payments
INNER JOIN [MemberMemberships] memberships ON memberships.[Id] = payments.[MemberMembershipId]
WHERE payments.[ProcessedByUserId] IN (N'Equipment and Inventory Staff', N'Equipment & Inventory Staff', N'equipment_inventory_staff');

UPDATE transactions
SET [ProcessedByUserId] = N'Membership and Payments Staff'
FROM [WalkInTransactions] transactions
WHERE [ProcessedByUserId] IN (N'Equipment and Inventory Staff', N'Equipment & Inventory Staff', N'equipment_inventory_staff');
""");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
