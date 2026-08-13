using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RMJHR_Gym_Management_System.Data;

#nullable disable

namespace RMJHR_Gym_Management_System.Data.Migrations;

/// <inheritdoc />
[DbContext(typeof(ApplicationDbContext))]
[Migration("202607270002_AddInventoryTransactionVoidMetadata")]
public partial class AddInventoryTransactionVoidMetadata : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF OBJECT_ID(N'dbo.InventoryTransactions', N'U') IS NOT NULL
            BEGIN
                IF COL_LENGTH(N'dbo.InventoryTransactions', N'IsVoided') IS NULL
                    ALTER TABLE dbo.InventoryTransactions ADD IsVoided bit NOT NULL CONSTRAINT DF_InventoryTransactions_IsVoided DEFAULT (0) WITH VALUES;

                IF COL_LENGTH(N'dbo.InventoryTransactions', N'VoidedAt') IS NULL
                    ALTER TABLE dbo.InventoryTransactions ADD VoidedAt datetime2 NULL;

                IF COL_LENGTH(N'dbo.InventoryTransactions', N'VoidedBy') IS NULL
                    ALTER TABLE dbo.InventoryTransactions ADD VoidedBy nvarchar(100) NOT NULL CONSTRAINT DF_InventoryTransactions_VoidedBy DEFAULT (N'') WITH VALUES;
            END;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF OBJECT_ID(N'dbo.InventoryTransactions', N'U') IS NOT NULL
            BEGIN
                IF COL_LENGTH(N'dbo.InventoryTransactions', N'VoidedBy') IS NOT NULL
                BEGIN
                    DECLARE @VoidedByConstraint nvarchar(128);
                    SELECT @VoidedByConstraint = dc.name
                    FROM sys.default_constraints dc
                    INNER JOIN sys.columns c ON c.default_object_id = dc.object_id
                    INNER JOIN sys.tables t ON t.object_id = c.object_id
                    INNER JOIN sys.schemas s ON s.schema_id = t.schema_id
                    WHERE s.name = N'dbo' AND t.name = N'InventoryTransactions' AND c.name = N'VoidedBy';

                    IF @VoidedByConstraint IS NOT NULL
                        EXEC(N'ALTER TABLE dbo.InventoryTransactions DROP CONSTRAINT [' + @VoidedByConstraint + N']');

                    ALTER TABLE dbo.InventoryTransactions DROP COLUMN VoidedBy;
                END;

                IF COL_LENGTH(N'dbo.InventoryTransactions', N'VoidedAt') IS NOT NULL
                    ALTER TABLE dbo.InventoryTransactions DROP COLUMN VoidedAt;

                IF COL_LENGTH(N'dbo.InventoryTransactions', N'IsVoided') IS NOT NULL
                BEGIN
                    DECLARE @IsVoidedConstraint nvarchar(128);
                    SELECT @IsVoidedConstraint = dc.name
                    FROM sys.default_constraints dc
                    INNER JOIN sys.columns c ON c.default_object_id = dc.object_id
                    INNER JOIN sys.tables t ON t.object_id = c.object_id
                    INNER JOIN sys.schemas s ON s.schema_id = t.schema_id
                    WHERE s.name = N'dbo' AND t.name = N'InventoryTransactions' AND c.name = N'IsVoided';

                    IF @IsVoidedConstraint IS NOT NULL
                        EXEC(N'ALTER TABLE dbo.InventoryTransactions DROP CONSTRAINT [' + @IsVoidedConstraint + N']');

                    ALTER TABLE dbo.InventoryTransactions DROP COLUMN IsVoided;
                END;
            END;
            """);
    }
}
