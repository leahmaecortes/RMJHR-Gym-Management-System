using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RMJHR_Gym_Management_System.Data;

#nullable disable

namespace RMJHR_Gym_Management_System.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20260921130000_AddMemberRestoreAudit")]
public partial class AddMemberRestoreAudit : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTime>("RestoredAt", "Members", "datetime2", nullable: true);
        migrationBuilder.AddColumn<int>("RestoredByUserId", "Members", "int", nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn("RestoredByUserId", "Members");
        migrationBuilder.DropColumn("RestoredAt", "Members");
    }
}
