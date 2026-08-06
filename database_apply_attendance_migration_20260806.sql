SET NOCOUNT ON;

IF COL_LENGTH(N'dbo.Attendance', N'AttendanceType') IS NULL
    ALTER TABLE dbo.Attendance ADD AttendanceType nvarchar(20) NOT NULL CONSTRAINT DF_Attendance_AttendanceType DEFAULT (N'Member');
GO

IF COL_LENGTH(N'dbo.Attendance', N'WalkInName') IS NULL
    ALTER TABLE dbo.Attendance ADD WalkInName nvarchar(120) NULL;
GO

IF COL_LENGTH(N'dbo.Attendance', N'CheckInDateTime') IS NULL
    ALTER TABLE dbo.Attendance ADD CheckInDateTime datetime2 NOT NULL CONSTRAINT DF_Attendance_CheckInDateTime DEFAULT (getdate());
GO

IF COL_LENGTH(N'dbo.Attendance', N'RecordedByUserId') IS NULL
    ALTER TABLE dbo.Attendance ADD RecordedByUserId nvarchar(100) NULL;
GO

IF COL_LENGTH(N'dbo.Attendance', N'CreatedAt') IS NULL
    ALTER TABLE dbo.Attendance ADD CreatedAt datetime2 NOT NULL CONSTRAINT DF_Attendance_CreatedAt DEFAULT (sysutcdatetime());
GO

UPDATE dbo.Attendance
SET AttendanceType = COALESCE(NULLIF(AttendanceType, N''), N'Member'),
    [Date] = CONVERT(date, CheckInDateTime),
    TimeIn = CONVERT(time, CheckInDateTime)
WHERE AttendanceType IS NULL OR AttendanceType = N'' OR [Date] <> CONVERT(date, CheckInDateTime);
GO

IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Attendance_Members_MemberId')
    ALTER TABLE dbo.Attendance DROP CONSTRAINT FK_Attendance_Members_MemberId;
GO

IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Attendance_MemberId_Date' AND object_id = OBJECT_ID(N'dbo.Attendance'))
    DROP INDEX IX_Attendance_MemberId_Date ON dbo.Attendance;
GO

IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.Attendance') AND name = N'MemberId' AND is_nullable = 0)
    ALTER TABLE dbo.Attendance ALTER COLUMN MemberId int NULL;
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Attendance_Members_MemberId')
    ALTER TABLE dbo.Attendance WITH CHECK ADD CONSTRAINT FK_Attendance_Members_MemberId FOREIGN KEY(MemberId) REFERENCES dbo.Members(Id);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Attendance_MemberId_Date' AND object_id = OBJECT_ID(N'dbo.Attendance'))
    CREATE INDEX IX_Attendance_MemberId_Date ON dbo.Attendance(MemberId, [Date]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Attendance_CheckInDateTime' AND object_id = OBJECT_ID(N'dbo.Attendance'))
    CREATE INDEX IX_Attendance_CheckInDateTime ON dbo.Attendance(CheckInDateTime);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Attendance_AttendanceType_Date' AND object_id = OBJECT_ID(N'dbo.Attendance'))
    CREATE INDEX IX_Attendance_AttendanceType_Date ON dbo.Attendance(AttendanceType, [Date]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Attendance_ValidType')
    ALTER TABLE dbo.Attendance WITH CHECK ADD CONSTRAINT CK_Attendance_ValidType CHECK
    (([AttendanceType] = N'Member' AND [MemberId] IS NOT NULL AND [WalkInName] IS NULL) OR ([AttendanceType] = N'WalkIn' AND [MemberId] IS NULL AND [WalkInName] IS NOT NULL));
GO

IF NOT EXISTS (SELECT 1 FROM dbo.__EFMigrationsHistory WHERE MigrationId = N'202608060002_ExtendAttendanceForWalkIns')
    INSERT dbo.__EFMigrationsHistory (MigrationId, ProductVersion) VALUES (N'202608060002_ExtendAttendanceForWalkIns', N'8.0.23');
GO
