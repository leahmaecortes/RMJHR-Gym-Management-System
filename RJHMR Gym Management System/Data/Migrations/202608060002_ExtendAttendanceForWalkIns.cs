using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RJHMR_Gym_Management_System.Data;

#nullable disable

namespace RJHMR_Gym_Management_System.Data.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("202608060002_ExtendAttendanceForWalkIns")]
public partial class ExtendAttendanceForWalkIns : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            SET NOCOUNT ON;

            IF COL_LENGTH(N'dbo.Attendance', N'AttendanceType') IS NULL
                ALTER TABLE dbo.Attendance ADD AttendanceType nvarchar(20) NOT NULL CONSTRAINT DF_Attendance_AttendanceType DEFAULT (N'Member');

            IF COL_LENGTH(N'dbo.Attendance', N'WalkInName') IS NULL
                ALTER TABLE dbo.Attendance ADD WalkInName nvarchar(120) NULL;

            IF COL_LENGTH(N'dbo.Attendance', N'CheckInDateTime') IS NULL
                ALTER TABLE dbo.Attendance ADD CheckInDateTime datetime2 NOT NULL CONSTRAINT DF_Attendance_CheckInDateTime DEFAULT (getdate());

            IF COL_LENGTH(N'dbo.Attendance', N'RecordedByUserId') IS NULL
                ALTER TABLE dbo.Attendance ADD RecordedByUserId nvarchar(100) NULL;

            IF COL_LENGTH(N'dbo.Attendance', N'CreatedAt') IS NULL
                ALTER TABLE dbo.Attendance ADD CreatedAt datetime2 NOT NULL CONSTRAINT DF_Attendance_CreatedAt DEFAULT (sysutcdatetime());

            UPDATE dbo.Attendance
            SET AttendanceType = COALESCE(NULLIF(AttendanceType, N''), N'Member'),
                CheckInDateTime = CASE
                    WHEN CheckInDateTime IS NULL THEN DATEADD(second, DATEDIFF(second, CONVERT(time, '00:00:00'), TimeIn), CONVERT(datetime2, CONVERT(date, [Date])))
                    ELSE CheckInDateTime
                END,
                [Date] = CONVERT(date, COALESCE(CheckInDateTime, [Date])),
                TimeIn = CONVERT(time, COALESCE(CheckInDateTime, [Date]))
            WHERE AttendanceType IS NULL OR AttendanceType = N'' OR CheckInDateTime IS NULL;

            IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Attendance_Members_MemberId')
                ALTER TABLE dbo.Attendance DROP CONSTRAINT FK_Attendance_Members_MemberId;

            IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Attendance_MemberId_Date' AND object_id = OBJECT_ID(N'dbo.Attendance'))
                DROP INDEX IX_Attendance_MemberId_Date ON dbo.Attendance;

            IF EXISTS
            (
                SELECT 1
                FROM sys.columns
                WHERE object_id = OBJECT_ID(N'dbo.Attendance')
                  AND name = N'MemberId'
                  AND is_nullable = 0
            )
                ALTER TABLE dbo.Attendance ALTER COLUMN MemberId int NULL;

            ALTER TABLE dbo.Attendance WITH CHECK ADD CONSTRAINT FK_Attendance_Members_MemberId
                FOREIGN KEY(MemberId) REFERENCES dbo.Members(Id);

            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Attendance_MemberId_Date' AND object_id = OBJECT_ID(N'dbo.Attendance'))
                CREATE INDEX IX_Attendance_MemberId_Date ON dbo.Attendance(MemberId, [Date]);

            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Attendance_CheckInDateTime' AND object_id = OBJECT_ID(N'dbo.Attendance'))
                CREATE INDEX IX_Attendance_CheckInDateTime ON dbo.Attendance(CheckInDateTime);

            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Attendance_AttendanceType_Date' AND object_id = OBJECT_ID(N'dbo.Attendance'))
                CREATE INDEX IX_Attendance_AttendanceType_Date ON dbo.Attendance(AttendanceType, [Date]);

            IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Attendance_ValidType')
                ALTER TABLE dbo.Attendance WITH CHECK ADD CONSTRAINT CK_Attendance_ValidType CHECK
                (([AttendanceType] = N'Member' AND [MemberId] IS NOT NULL AND [WalkInName] IS NULL) OR ([AttendanceType] = N'WalkIn' AND [MemberId] IS NULL AND [WalkInName] IS NOT NULL));
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Attendance_ValidType')
                ALTER TABLE dbo.Attendance DROP CONSTRAINT CK_Attendance_ValidType;

            IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Attendance_CheckInDateTime' AND object_id = OBJECT_ID(N'dbo.Attendance'))
                DROP INDEX IX_Attendance_CheckInDateTime ON dbo.Attendance;

            IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Attendance_AttendanceType_Date' AND object_id = OBJECT_ID(N'dbo.Attendance'))
                DROP INDEX IX_Attendance_AttendanceType_Date ON dbo.Attendance;
            """);
    }
}
