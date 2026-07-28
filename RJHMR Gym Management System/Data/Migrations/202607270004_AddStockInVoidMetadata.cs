using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RJHMR_Gym_Management_System.Data;

#nullable disable

namespace RJHMR_Gym_Management_System.Data.Migrations;

/// <inheritdoc />
[DbContext(typeof(ApplicationDbContext))]
[Migration("202607270004_AddStockInVoidMetadata")]
public partial class AddStockInVoidMetadata : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF OBJECT_ID(N'dbo.StockInHeaders', N'U') IS NOT NULL
            BEGIN
                IF COL_LENGTH(N'dbo.StockInHeaders', N'VoidedAt') IS NULL
                    ALTER TABLE dbo.StockInHeaders ADD VoidedAt datetime2 NULL;

                IF COL_LENGTH(N'dbo.StockInHeaders', N'VoidedBy') IS NULL
                    ALTER TABLE dbo.StockInHeaders ADD VoidedBy nvarchar(100) NOT NULL CONSTRAINT DF_StockInHeaders_VoidedBy DEFAULT (N'') WITH VALUES;
            END;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF OBJECT_ID(N'dbo.StockInHeaders', N'U') IS NOT NULL
            BEGIN
                IF COL_LENGTH(N'dbo.StockInHeaders', N'VoidedBy') IS NOT NULL
                BEGIN
                    DECLARE @VoidedByConstraint nvarchar(128);
                    SELECT @VoidedByConstraint = dc.name
                    FROM sys.default_constraints dc
                    INNER JOIN sys.columns c ON c.default_object_id = dc.object_id
                    INNER JOIN sys.tables t ON t.object_id = c.object_id
                    INNER JOIN sys.schemas s ON s.schema_id = t.schema_id
                    WHERE s.name = N'dbo' AND t.name = N'StockInHeaders' AND c.name = N'VoidedBy';

                    IF @VoidedByConstraint IS NOT NULL
                        EXEC(N'ALTER TABLE dbo.StockInHeaders DROP CONSTRAINT [' + @VoidedByConstraint + N']');

                    ALTER TABLE dbo.StockInHeaders DROP COLUMN VoidedBy;
                END;

                IF COL_LENGTH(N'dbo.StockInHeaders', N'VoidedAt') IS NOT NULL
                    ALTER TABLE dbo.StockInHeaders DROP COLUMN VoidedAt;
            END;
            """);
    }
}
