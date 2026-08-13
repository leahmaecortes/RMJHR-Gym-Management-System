using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RMJHR_Gym_Management_System.Data.Migrations;

[Migration("202608080004_AddUserEmailAndInitialAdmin")]
public partial class AddUserEmailAndInitialAdmin : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(@"
            IF COL_LENGTH(N'dbo.Users', N'Email') IS NULL
                ALTER TABLE dbo.Users ADD Email nvarchar(254) NOT NULL CONSTRAINT DF_Users_Email DEFAULT (N'') WITH VALUES;

            EXEC(N'
                UPDATE dbo.Users
                SET Email = CONCAT(N''user'', Id, N''@rmjhrgym.local'')
                WHERE Email IS NULL OR LTRIM(RTRIM(Email)) = N'''';
            ');

            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Users_Email' AND object_id = OBJECT_ID(N'dbo.Users'))
                EXEC(N'CREATE UNIQUE INDEX IX_Users_Email ON dbo.Users(Email);');
        ");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(@"
            IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Users_Email' AND object_id = OBJECT_ID(N'dbo.Users'))
                DROP INDEX IX_Users_Email ON dbo.Users;

            IF COL_LENGTH(N'dbo.Users', N'Email') IS NOT NULL
            BEGIN
                DECLARE @UsersEmailConstraint nvarchar(128);
                SELECT @UsersEmailConstraint = dc.name
                FROM sys.default_constraints dc
                JOIN sys.columns c ON c.default_object_id = dc.object_id
                JOIN sys.tables t ON t.object_id = c.object_id
                JOIN sys.schemas s ON s.schema_id = t.schema_id
                WHERE s.name = N'dbo' AND t.name = N'Users' AND c.name = N'Email';

                IF @UsersEmailConstraint IS NOT NULL
                    EXEC(N'ALTER TABLE dbo.Users DROP CONSTRAINT [' + @UsersEmailConstraint + N']');

                ALTER TABLE dbo.Users DROP COLUMN Email;
            END
        ");
    }
}
