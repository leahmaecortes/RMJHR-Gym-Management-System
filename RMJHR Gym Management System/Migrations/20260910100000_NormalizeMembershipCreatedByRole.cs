using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RMJHR_Gym_Management_System.Data;

#nullable disable

namespace RMJHR_Gym_Management_System.Migrations
{
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20260910100000_NormalizeMembershipCreatedByRole")]
    public partial class NormalizeMembershipCreatedByRole : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
DECLARE @MembershipStaff nvarchar(100) = N'Membership and Payments Staff';

UPDATE membershipTypes
SET [CreatedByUserId] = CASE
    WHEN users.[Role] = N'Admin' OR LOWER(LTRIM(RTRIM(membershipTypes.[CreatedByUserId]))) IN (N'admin', N'rmjhr', N'system') THEN N'Admin'
    WHEN users.[Role] = N'Equipment' OR users.[Role] = N'equipment_inventory_staff' OR users.[Role] = N'Equipment and Inventory Staff' THEN N'Equipment and Inventory Staff'
    ELSE @MembershipStaff
END
FROM [MembershipTypes] membershipTypes
LEFT JOIN [Users] users ON users.[Username] = membershipTypes.[CreatedByUserId]
    OR users.[Email] = membershipTypes.[CreatedByUserId]
    OR users.[FullName] = membershipTypes.[CreatedByUserId]
WHERE membershipTypes.[CreatedByUserId] IS NOT NULL;

UPDATE memberships
SET [CreatedByUserId] = CASE
    WHEN users.[Role] = N'Admin' OR LOWER(LTRIM(RTRIM(memberships.[CreatedByUserId]))) IN (N'admin', N'rmjhr', N'system') THEN N'Admin'
    WHEN users.[Role] = N'Equipment' OR users.[Role] = N'equipment_inventory_staff' OR users.[Role] = N'Equipment and Inventory Staff' THEN N'Equipment and Inventory Staff'
    ELSE @MembershipStaff
END
FROM [MemberMemberships] memberships
LEFT JOIN [Users] users ON users.[Username] = memberships.[CreatedByUserId]
    OR users.[Email] = memberships.[CreatedByUserId]
    OR users.[FullName] = memberships.[CreatedByUserId]
WHERE memberships.[CreatedByUserId] IS NOT NULL;

UPDATE payments
SET [ProcessedByUserId] = CASE
    WHEN users.[Role] = N'Admin' OR LOWER(LTRIM(RTRIM(payments.[ProcessedByUserId]))) IN (N'admin', N'rmjhr', N'system') THEN N'Admin'
    WHEN users.[Role] = N'Equipment' OR users.[Role] = N'equipment_inventory_staff' OR users.[Role] = N'Equipment and Inventory Staff' THEN N'Equipment and Inventory Staff'
    ELSE @MembershipStaff
END
FROM [Payments] payments
LEFT JOIN [Users] users ON users.[Username] = payments.[ProcessedByUserId]
    OR users.[Email] = payments.[ProcessedByUserId]
    OR users.[FullName] = payments.[ProcessedByUserId];

UPDATE transactions
SET [ProcessedByUserId] = CASE
    WHEN users.[Role] = N'Admin' OR LOWER(LTRIM(RTRIM(transactions.[ProcessedByUserId]))) IN (N'admin', N'rmjhr', N'system') THEN N'Admin'
    WHEN users.[Role] = N'Equipment' OR users.[Role] = N'equipment_inventory_staff' OR users.[Role] = N'Equipment and Inventory Staff' THEN N'Equipment and Inventory Staff'
    ELSE @MembershipStaff
END
FROM [WalkInTransactions] transactions
LEFT JOIN [Users] users ON users.[Username] = transactions.[ProcessedByUserId]
    OR users.[Email] = transactions.[ProcessedByUserId]
    OR users.[FullName] = transactions.[ProcessedByUserId];
""");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
