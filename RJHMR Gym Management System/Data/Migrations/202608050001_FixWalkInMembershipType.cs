using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RJHMR_Gym_Management_System.Data;

#nullable disable

namespace RJHMR_Gym_Management_System.Data.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("202608050001_FixWalkInMembershipType")]
public partial class FixWalkInMembershipType : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            SET QUOTED_IDENTIFIER ON;
            SET ANSI_NULLS ON;
            SET ANSI_PADDING ON;
            SET ANSI_WARNINGS ON;
            SET ARITHABORT ON;
            SET CONCAT_NULL_YIELDS_NULL ON;
            SET NUMERIC_ROUNDABORT OFF;

            IF OBJECT_ID(N'dbo.MembershipTypes', N'U') IS NOT NULL
            BEGIN
                DECLARE @WalkInId int;

                SELECT TOP (1) @WalkInId = Id
                FROM dbo.MembershipTypes
                WHERE PlanCategory = N'WalkIn'
                ORDER BY CASE WHEN Name IN (N'Walk-In', N'Walk-in') THEN 0 ELSE 1 END, Id;

                IF @WalkInId IS NULL
                BEGIN
                    INSERT dbo.MembershipTypes
                        (Name, Description, PlanCategory, Price, DurationValue, DurationUnit, IsSubscription, IsActive, CreatedByUserId, UpdatedByUserId)
                    VALUES
                        (N'Walk-In', N'Single-day gym access', N'WalkIn', 150, 1, N'Day', 0, 1, N'System', N'System');

                    SET @WalkInId = CONVERT(int, SCOPE_IDENTITY());
                END;

                UPDATE dbo.MembershipTypes
                SET
                    Name = N'Walk-In',
                    Description = N'Single-day gym access',
                    PlanCategory = N'WalkIn',
                    Price = CASE WHEN Price > 0 THEN Price ELSE 150 END,
                    DurationValue = 1,
                    DurationUnit = N'Day',
                    IsSubscription = 0,
                    IsActive = 1,
                    UpdatedAt = SYSUTCDATETIME(),
                    UpdatedByUserId = N'System'
                WHERE Id = @WalkInId;

                UPDATE dbo.MembershipTypes
                SET
                    Name = CONCAT(N'Archived Walk-In ', Id),
                    Description = COALESCE(NULLIF(Description, N''), N'Archived duplicate Walk-In record preserved for history.'),
                    PlanCategory = N'Subscription',
                    Price = CASE WHEN Price > 0 THEN Price ELSE 1 END,
                    DurationValue = CASE WHEN DurationValue > 0 THEN DurationValue ELSE 1 END,
                    DurationUnit = CASE WHEN DurationUnit IN (N'Day', N'Week', N'Month', N'Year') THEN DurationUnit ELSE N'Day' END,
                    IsSubscription = 1,
                    IsActive = 0,
                    UpdatedAt = SYSUTCDATETIME(),
                    UpdatedByUserId = N'System'
                WHERE PlanCategory = N'WalkIn'
                  AND Id <> @WalkInId;

                UPDATE dbo.MembershipTypes
                SET Price = CASE WHEN Name = N'Monthly' THEN 500 ELSE 1 END
                WHERE Price <= 0;

                UPDATE dbo.MembershipTypes
                SET DurationValue = 1
                WHERE DurationValue <= 0;

                UPDATE dbo.MembershipTypes
                SET DurationUnit = N'Month'
                WHERE DurationUnit NOT IN (N'Day', N'Week', N'Month', N'Year');

                UPDATE dbo.MembershipTypes
                SET IsSubscription = CASE WHEN PlanCategory = N'Subscription' THEN 1 ELSE 0 END;

                IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_MembershipTypes_ValidValues')
                    ALTER TABLE dbo.MembershipTypes DROP CONSTRAINT CK_MembershipTypes_ValidValues;

                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_MembershipTypes_SingleWalkIn' AND object_id = OBJECT_ID(N'dbo.MembershipTypes'))
                    CREATE UNIQUE INDEX IX_MembershipTypes_SingleWalkIn
                    ON dbo.MembershipTypes(PlanCategory)
                    WHERE PlanCategory = N'WalkIn';

                ALTER TABLE dbo.MembershipTypes WITH CHECK ADD CONSTRAINT CK_MembershipTypes_ValidValues CHECK
                (
                    [Price] > 0
                    AND [DurationValue] > 0
                    AND [PlanCategory] IN (N'WalkIn', N'Subscription')
                    AND [DurationUnit] IN (N'Day', N'Week', N'Month', N'Year')
                    AND ([PlanCategory] <> N'WalkIn' OR
                        ([Name] = N'Walk-In'
                         AND ISNULL([Description], N'') = N'Single-day gym access'
                         AND [DurationValue] = 1
                         AND [DurationUnit] = N'Day'
                         AND [IsSubscription] = 0))
                    AND ([PlanCategory] <> N'Subscription' OR [IsSubscription] = 1)
                );
            END;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            SET QUOTED_IDENTIFIER ON;
            SET ANSI_NULLS ON;
            SET ANSI_PADDING ON;
            SET ANSI_WARNINGS ON;
            SET ARITHABORT ON;
            SET CONCAT_NULL_YIELDS_NULL ON;
            SET NUMERIC_ROUNDABORT OFF;

            IF OBJECT_ID(N'dbo.MembershipTypes', N'U') IS NOT NULL
            BEGIN
                IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_MembershipTypes_SingleWalkIn' AND object_id = OBJECT_ID(N'dbo.MembershipTypes'))
                    DROP INDEX IX_MembershipTypes_SingleWalkIn ON dbo.MembershipTypes;

                IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_MembershipTypes_ValidValues')
                    ALTER TABLE dbo.MembershipTypes DROP CONSTRAINT CK_MembershipTypes_ValidValues;

                ALTER TABLE dbo.MembershipTypes WITH CHECK ADD CONSTRAINT CK_MembershipTypes_ValidValues CHECK
                (
                    [Price] >= 0
                    AND [DurationValue] > 0
                    AND [PlanCategory] IN (N'WalkIn', N'Subscription')
                    AND [DurationUnit] IN (N'Day', N'Week', N'Month', N'Year')
                );
            END;
            """);
    }
}
