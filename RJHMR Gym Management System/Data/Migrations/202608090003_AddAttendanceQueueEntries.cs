using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RJHMR_Gym_Management_System.Data.Migrations
{
    [Migration("202608090003_AddAttendanceQueueEntries")]
    public partial class AddAttendanceQueueEntries : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
            SET ANSI_NULLS ON;
            SET QUOTED_IDENTIFIER ON;

            IF OBJECT_ID(N'dbo.AttendanceQueueEntries', N'U') IS NULL
            BEGIN
                CREATE TABLE dbo.AttendanceQueueEntries
                (
                    Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_AttendanceQueueEntries PRIMARY KEY,
                    EntryType nvarchar(20) NOT NULL,
                    MemberId int NULL,
                    WalkInTransactionId int NULL,
                    DisplayName nvarchar(120) NOT NULL,
                    ReferenceCode nvarchar(80) NOT NULL CONSTRAINT DF_AttendanceQueueEntries_ReferenceCode DEFAULT (N''),
                    PlanName nvarchar(100) NOT NULL CONSTRAINT DF_AttendanceQueueEntries_PlanName DEFAULT (N''),
                    [Status] nvarchar(20) NOT NULL CONSTRAINT DF_AttendanceQueueEntries_Status DEFAULT (N'Waiting'),
                    QueuedAt datetime2 NOT NULL CONSTRAINT DF_AttendanceQueueEntries_QueuedAt DEFAULT (getdate()),
                    ServedAt datetime2 NULL,
                    CompletedAt datetime2 NULL,
                    CancelledAt datetime2 NULL,
                    AttendanceId int NULL,
                    CreatedBy nvarchar(100) NOT NULL CONSTRAINT DF_AttendanceQueueEntries_CreatedBy DEFAULT (N'System'),
                    UpdatedBy nvarchar(100) NULL,
                    CONSTRAINT CK_AttendanceQueueEntries_ValidType CHECK
                    (([EntryType] = N'Member' AND [MemberId] IS NOT NULL AND [WalkInTransactionId] IS NULL) OR ([EntryType] = N'WalkIn' AND [MemberId] IS NULL AND [WalkInTransactionId] IS NOT NULL)),
                    CONSTRAINT CK_AttendanceQueueEntries_ValidStatus CHECK
                    ([Status] IN (N'Waiting', N'Serving', N'Completed', N'Cancelled')),
                    CONSTRAINT FK_AttendanceQueueEntries_Members_MemberId FOREIGN KEY (MemberId) REFERENCES dbo.Members(Id),
                    CONSTRAINT FK_AttendanceQueueEntries_WalkInTransactions_WalkInTransactionId FOREIGN KEY (WalkInTransactionId) REFERENCES dbo.WalkInTransactions(Id),
                    CONSTRAINT FK_AttendanceQueueEntries_Attendance_AttendanceId FOREIGN KEY (AttendanceId) REFERENCES dbo.Attendance(Id)
                );
            END

            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_AttendanceQueueEntries_Status_QueuedAt' AND object_id = OBJECT_ID(N'dbo.AttendanceQueueEntries'))
                CREATE INDEX IX_AttendanceQueueEntries_Status_QueuedAt ON dbo.AttendanceQueueEntries([Status], QueuedAt);

            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_AttendanceQueueEntries_Status_Serving' AND object_id = OBJECT_ID(N'dbo.AttendanceQueueEntries'))
                CREATE UNIQUE INDEX IX_AttendanceQueueEntries_Status_Serving ON dbo.AttendanceQueueEntries([Status]) WHERE [Status] = N'Serving';

            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_AttendanceQueueEntries_MemberId_Active' AND object_id = OBJECT_ID(N'dbo.AttendanceQueueEntries'))
                CREATE UNIQUE INDEX IX_AttendanceQueueEntries_MemberId_Active ON dbo.AttendanceQueueEntries(MemberId) WHERE [MemberId] IS NOT NULL AND [Status] IN (N'Waiting', N'Serving');

            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_AttendanceQueueEntries_WalkInTransactionId_Active' AND object_id = OBJECT_ID(N'dbo.AttendanceQueueEntries'))
                CREATE UNIQUE INDEX IX_AttendanceQueueEntries_WalkInTransactionId_Active ON dbo.AttendanceQueueEntries(WalkInTransactionId) WHERE [WalkInTransactionId] IS NOT NULL AND [Status] IN (N'Waiting', N'Serving');
            """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
            IF OBJECT_ID(N'dbo.AttendanceQueueEntries', N'U') IS NOT NULL
                DROP TABLE dbo.AttendanceQueueEntries;
            """);
        }
    }
}
