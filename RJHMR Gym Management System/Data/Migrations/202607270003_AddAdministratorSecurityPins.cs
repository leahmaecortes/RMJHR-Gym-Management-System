using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RJHMR_Gym_Management_System.Data;

#nullable disable

namespace RJHMR_Gym_Management_System.Data.Migrations;

/// <inheritdoc />
[DbContext(typeof(ApplicationDbContext))]
[Migration("202607270003_AddAdministratorSecurityPins")]
public partial class AddAdministratorSecurityPins : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF OBJECT_ID(N'dbo.Users', N'U') IS NULL
            BEGIN
                CREATE TABLE dbo.Users
                (
                    Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Users PRIMARY KEY,
                    FullName nvarchar(100) NOT NULL,
                    Username nvarchar(50) NOT NULL,
                    Password nvarchar(max) NOT NULL,
                    Role nvarchar(max) NOT NULL,
                    IsActive bit NOT NULL CONSTRAINT DF_Users_IsActive DEFAULT (1),
                    ProfilePicture nvarchar(max) NULL,
                    CreatedAt datetime2 NOT NULL
                );

                CREATE UNIQUE INDEX IX_Users_Username ON dbo.Users(Username);
            END
            ELSE
            BEGIN
                IF COL_LENGTH(N'dbo.Users', N'IsActive') IS NULL
                    ALTER TABLE dbo.Users ADD IsActive bit NOT NULL CONSTRAINT DF_Users_IsActive DEFAULT (1) WITH VALUES;
            END;

            IF OBJECT_ID(N'dbo.AdministratorSecurityPins', N'U') IS NULL
            BEGIN
                CREATE TABLE dbo.AdministratorSecurityPins
                (
                    Id bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_AdministratorSecurityPins PRIMARY KEY,
                    AdministratorUserId int NOT NULL,
                    PinHash nvarchar(500) NOT NULL,
                    CreatedAt datetime2 NOT NULL,
                    UpdatedAt datetime2 NOT NULL,
                    FailedAttemptCount int NOT NULL,
                    LockedUntil datetime2 NULL,
                    IsActive bit NOT NULL CONSTRAINT DF_AdministratorSecurityPins_IsActive DEFAULT (1),
                    CONSTRAINT FK_AdministratorSecurityPins_Users_AdministratorUserId FOREIGN KEY (AdministratorUserId) REFERENCES dbo.Users(Id)
                );

                CREATE UNIQUE INDEX IX_AdministratorSecurityPins_AdministratorUserId
                    ON dbo.AdministratorSecurityPins(AdministratorUserId)
                    WHERE [IsActive] = 1;
            END;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF OBJECT_ID(N'dbo.AdministratorSecurityPins', N'U') IS NOT NULL
                DROP TABLE dbo.AdministratorSecurityPins;

            IF OBJECT_ID(N'dbo.Users', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.Users', N'IsActive') IS NOT NULL
            BEGIN
                DECLARE @UsersIsActiveConstraint nvarchar(128);
                SELECT @UsersIsActiveConstraint = dc.name
                FROM sys.default_constraints dc
                INNER JOIN sys.columns c ON c.default_object_id = dc.object_id
                INNER JOIN sys.tables t ON t.object_id = c.object_id
                INNER JOIN sys.schemas s ON s.schema_id = t.schema_id
                WHERE s.name = N'dbo' AND t.name = N'Users' AND c.name = N'IsActive';

                IF @UsersIsActiveConstraint IS NOT NULL
                    EXEC(N'ALTER TABLE dbo.Users DROP CONSTRAINT [' + @UsersIsActiveConstraint + N']');

                ALTER TABLE dbo.Users DROP COLUMN IsActive;
            END;
            """);
    }
}
