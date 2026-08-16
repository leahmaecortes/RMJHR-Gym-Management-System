using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RMJHR_Gym_Management_System.Data;

#nullable disable

namespace RMJHR_Gym_Management_System.Data.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("202607300001_AddMembershipManagementModule")]
public partial class AddMembershipManagementModule : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF OBJECT_ID(N'dbo.MembershipTypes', N'U') IS NULL
            BEGIN
                CREATE TABLE dbo.MembershipTypes
                (
                    Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_MembershipTypes PRIMARY KEY,
                    Name nvarchar(100) NOT NULL,
                    Description nvarchar(500) NULL,
                    PlanCategory nvarchar(30) NOT NULL,
                    Price decimal(18,2) NOT NULL CONSTRAINT DF_MembershipTypes_Price DEFAULT (0),
                    DurationValue int NOT NULL CONSTRAINT DF_MembershipTypes_DurationValue DEFAULT (1),
                    DurationUnit nvarchar(20) NOT NULL,
                    IsSubscription bit NOT NULL CONSTRAINT DF_MembershipTypes_IsSubscription DEFAULT (1),
                    IsActive bit NOT NULL CONSTRAINT DF_MembershipTypes_IsActive DEFAULT (1),
                    CreatedAt datetime2 NOT NULL CONSTRAINT DF_MembershipTypes_CreatedAt DEFAULT (sysutcdatetime()),
                    UpdatedAt datetime2 NULL,
                    CreatedByUserId nvarchar(100) NULL,
                    UpdatedByUserId nvarchar(100) NULL,
                    RowVersion rowversion NOT NULL,
                    CONSTRAINT CK_MembershipTypes_ValidValues CHECK ([Price] >= 0 AND [DurationValue] > 0 AND [PlanCategory] IN (N'WalkIn', N'Subscription') AND [DurationUnit] IN (N'Day', N'Week', N'Month', N'Year'))
                );
            END;

            IF COL_LENGTH(N'dbo.MembershipTypes', N'RowVersion') IS NULL
                ALTER TABLE dbo.MembershipTypes ADD RowVersion rowversion;

            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_MembershipTypes_Name' AND object_id = OBJECT_ID(N'dbo.MembershipTypes'))
                CREATE UNIQUE INDEX IX_MembershipTypes_Name ON dbo.MembershipTypes(Name);

            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_MembershipTypes_IsActive_PlanCategory' AND object_id = OBJECT_ID(N'dbo.MembershipTypes'))
                CREATE INDEX IX_MembershipTypes_IsActive_PlanCategory ON dbo.MembershipTypes(IsActive, PlanCategory);

            IF OBJECT_ID(N'dbo.Members', N'U') IS NULL
            BEGIN
                CREATE TABLE dbo.Members
                (
                    Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Members PRIMARY KEY,
                    MemberCode nvarchar(30) NOT NULL,
                    FirstName nvarchar(100) NOT NULL,
                    LastName nvarchar(100) NOT NULL,
                    Gender nvarchar(30) NOT NULL CONSTRAINT DF_Members_Gender DEFAULT (N''),
                    BirthDate datetime2 NOT NULL CONSTRAINT DF_Members_BirthDate DEFAULT ('19000101'),
                    ContactNumber nvarchar(30) NOT NULL CONSTRAINT DF_Members_ContactNumber DEFAULT (N''),
                    Address nvarchar(250) NOT NULL CONSTRAINT DF_Members_Address DEFAULT (N''),
                    MembershipType nvarchar(100) NOT NULL CONSTRAINT DF_Members_MembershipType DEFAULT (N''),
                    MembershipTypeId int NULL,
                    CurrentMembershipId int NULL,
                    StartDate datetime2 NOT NULL CONSTRAINT DF_Members_StartDate DEFAULT (sysutcdatetime()),
                    ExpirationDate datetime2 NOT NULL CONSTRAINT DF_Members_ExpirationDate DEFAULT (sysutcdatetime()),
                    IsActive bit NOT NULL CONSTRAINT DF_Members_IsActive DEFAULT (1),
                    Photo nvarchar(max) NULL
                );
            END;

            IF COL_LENGTH(N'dbo.Members', N'MembershipTypeId') IS NULL ALTER TABLE dbo.Members ADD MembershipTypeId int NULL;
            IF COL_LENGTH(N'dbo.Members', N'CurrentMembershipId') IS NULL ALTER TABLE dbo.Members ADD CurrentMembershipId int NULL;
            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Members_MemberCode' AND object_id = OBJECT_ID(N'dbo.Members'))
                CREATE UNIQUE INDEX IX_Members_MemberCode ON dbo.Members(MemberCode);

            IF OBJECT_ID(N'dbo.MemberMemberships', N'U') IS NULL
            BEGIN
                CREATE TABLE dbo.MemberMemberships
                (
                    Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_MemberMemberships PRIMARY KEY,
                    MemberId int NOT NULL,
                    MembershipTypeId int NOT NULL,
                    MembershipTypeNameSnapshot nvarchar(100) NOT NULL,
                    PriceSnapshot decimal(18,2) NOT NULL,
                    StartDate datetime2 NOT NULL,
                    ExpirationDate datetime2 NOT NULL,
                    Status nvarchar(40) NOT NULL,
                    AmountPaid decimal(18,2) NOT NULL,
                    PaymentStatus nvarchar(40) NOT NULL,
                    CreatedAt datetime2 NOT NULL CONSTRAINT DF_MemberMemberships_CreatedAt DEFAULT (sysutcdatetime()),
                    UpdatedAt datetime2 NULL,
                    CreatedByUserId nvarchar(100) NULL,
                    IsActive bit NOT NULL CONSTRAINT DF_MemberMemberships_IsActive DEFAULT (1),
                    CancelledAt datetime2 NULL,
                    CancellationReason nvarchar(500) NULL,
                    CONSTRAINT CK_MemberMemberships_NonNegativeAmounts CHECK ([PriceSnapshot] >= 0 AND [AmountPaid] >= 0)
                );
            END;

            IF COL_LENGTH(N'dbo.MemberMemberships', N'UpdatedAt') IS NULL ALTER TABLE dbo.MemberMemberships ADD UpdatedAt datetime2 NULL;
            IF COL_LENGTH(N'dbo.MemberMemberships', N'CreatedByUserId') IS NULL ALTER TABLE dbo.MemberMemberships ADD CreatedByUserId nvarchar(100) NULL;
            IF COL_LENGTH(N'dbo.MemberMemberships', N'IsActive') IS NULL ALTER TABLE dbo.MemberMemberships ADD IsActive bit NOT NULL CONSTRAINT DF_MemberMemberships_IsActive DEFAULT (1) WITH VALUES;
            IF COL_LENGTH(N'dbo.MemberMemberships', N'CancelledAt') IS NULL ALTER TABLE dbo.MemberMemberships ADD CancelledAt datetime2 NULL;
            IF COL_LENGTH(N'dbo.MemberMemberships', N'CancellationReason') IS NULL ALTER TABLE dbo.MemberMemberships ADD CancellationReason nvarchar(500) NULL;

            IF OBJECT_ID(N'dbo.Payments', N'U') IS NULL
            BEGIN
                CREATE TABLE dbo.Payments
                (
                    Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Payments PRIMARY KEY,
                    MemberId int NOT NULL,
                    Amount decimal(18,2) NOT NULL,
                    PaymentType nvarchar(40) NOT NULL,
                    MembershipTypeId int NULL,
                    MemberMembershipId int NULL,
                    MembershipTypeNameSnapshot nvarchar(100) NOT NULL CONSTRAINT DF_Payments_MembershipTypeNameSnapshot DEFAULT (N''),
                    PriceSnapshot decimal(18,2) NOT NULL CONSTRAINT DF_Payments_PriceSnapshot DEFAULT (0),
                    PaymentDate datetime2 NOT NULL CONSTRAINT DF_Payments_PaymentDate DEFAULT (sysutcdatetime()),
                    Status nvarchar(40) NOT NULL CONSTRAINT DF_Payments_Status DEFAULT (N'Paid'),
                    ProcessedByUserId nvarchar(100) NOT NULL CONSTRAINT DF_Payments_ProcessedByUserId DEFAULT (N'System')
                );
            END;

            IF COL_LENGTH(N'dbo.Payments', N'MembershipTypeId') IS NULL ALTER TABLE dbo.Payments ADD MembershipTypeId int NULL;
            IF COL_LENGTH(N'dbo.Payments', N'MemberMembershipId') IS NULL ALTER TABLE dbo.Payments ADD MemberMembershipId int NULL;
            IF COL_LENGTH(N'dbo.Payments', N'MembershipTypeNameSnapshot') IS NULL ALTER TABLE dbo.Payments ADD MembershipTypeNameSnapshot nvarchar(100) NOT NULL CONSTRAINT DF_Payments_MembershipTypeNameSnapshot DEFAULT (N'') WITH VALUES;
            IF COL_LENGTH(N'dbo.Payments', N'PriceSnapshot') IS NULL ALTER TABLE dbo.Payments ADD PriceSnapshot decimal(18,2) NOT NULL CONSTRAINT DF_Payments_PriceSnapshot DEFAULT (0) WITH VALUES;
            IF COL_LENGTH(N'dbo.Payments', N'ProcessedByUserId') IS NULL ALTER TABLE dbo.Payments ADD ProcessedByUserId nvarchar(100) NOT NULL CONSTRAINT DF_Payments_ProcessedByUserId DEFAULT (N'System') WITH VALUES;
            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Payments_MemberMembershipId' AND object_id = OBJECT_ID(N'dbo.Payments'))
                CREATE UNIQUE INDEX IX_Payments_MemberMembershipId ON dbo.Payments(MemberMembershipId) WHERE MemberMembershipId IS NOT NULL;
            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Payments_PaymentDate' AND object_id = OBJECT_ID(N'dbo.Payments'))
                CREATE INDEX IX_Payments_PaymentDate ON dbo.Payments(PaymentDate);

            IF OBJECT_ID(N'dbo.Attendance', N'U') IS NULL
            BEGIN
                CREATE TABLE dbo.Attendance
                (
                    Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Attendance PRIMARY KEY,
                    MemberId int NOT NULL,
                    Date datetime2 NOT NULL CONSTRAINT DF_Attendance_Date DEFAULT (sysutcdatetime()),
                    TimeIn time NOT NULL,
                    TimeOut time NULL
                );
            END;

            IF COL_LENGTH(N'dbo.Attendance', N'Date') IS NULL ALTER TABLE dbo.Attendance ADD [Date] datetime2 NOT NULL CONSTRAINT DF_Attendance_Date DEFAULT (sysutcdatetime()) WITH VALUES;
            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Attendance_MemberId_Date' AND object_id = OBJECT_ID(N'dbo.Attendance'))
                CREATE INDEX IX_Attendance_MemberId_Date ON dbo.Attendance(MemberId, [Date]);

            IF NOT EXISTS (SELECT 1 FROM dbo.MembershipTypes WHERE Name = N'Walk-in')
                INSERT dbo.MembershipTypes (Name, Description, PlanCategory, Price, DurationValue, DurationUnit, IsSubscription, IsActive, CreatedByUserId, UpdatedByUserId) VALUES (N'Walk-in', N'Single-day gym access', N'WalkIn', 0, 1, N'Day', 0, 1, N'System', N'System');
            IF NOT EXISTS (SELECT 1 FROM dbo.MembershipTypes WHERE Name = N'Monthly')
                INSERT dbo.MembershipTypes (Name, Description, PlanCategory, Price, DurationValue, DurationUnit, IsSubscription, IsActive, CreatedByUserId, UpdatedByUserId) VALUES (N'Monthly', N'One-month gym membership', N'Subscription', 0, 1, N'Month', 1, 1, N'System', N'System');
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF OBJECT_ID(N'dbo.Attendance', N'U') IS NOT NULL DROP TABLE dbo.Attendance;
            IF OBJECT_ID(N'dbo.Payments', N'U') IS NOT NULL DROP TABLE dbo.Payments;
            IF OBJECT_ID(N'dbo.MemberMemberships', N'U') IS NOT NULL DROP TABLE dbo.MemberMemberships;
            IF OBJECT_ID(N'dbo.Members', N'U') IS NOT NULL DROP TABLE dbo.Members;
            IF OBJECT_ID(N'dbo.MembershipTypes', N'U') IS NOT NULL DROP TABLE dbo.MembershipTypes;
            """);
    }
}

