using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RMJHR_Gym_Management_System.Data;

#nullable disable

namespace RMJHR_Gym_Management_System.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20260921120000_AddMemberArchiving")]
public partial class AddMemberArchiving : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "IsArchived",
            table: "Members",
            type: "bit",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<DateTime>(
            name: "ArchivedAt",
            table: "Members",
            type: "datetime2",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ArchivedByUserId",
            table: "Members",
            type: "int",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_Members_IsArchived",
            table: "Members",
            column: "IsArchived");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(name: "IX_Members_IsArchived", table: "Members");
        migrationBuilder.DropColumn(name: "ArchivedByUserId", table: "Members");
        migrationBuilder.DropColumn(name: "ArchivedAt", table: "Members");
        migrationBuilder.DropColumn(name: "IsArchived", table: "Members");
    }
}
