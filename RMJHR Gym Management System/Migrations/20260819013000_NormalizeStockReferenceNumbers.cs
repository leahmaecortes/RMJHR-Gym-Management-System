using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RMJHR_Gym_Management_System.Data;

#nullable disable

namespace RMJHR_Gym_Management_System.Migrations
{
    /// <inheritdoc />
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20260819013000_NormalizeStockReferenceNumbers")]
    public partial class NormalizeStockReferenceNumbers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
DECLARE @Mappings TABLE
(
    OldReferenceNumber nvarchar(120) NOT NULL PRIMARY KEY,
    NewReferenceNumber nvarchar(120) NOT NULL UNIQUE
);

DECLARE @OldReferenceNumber nvarchar(120);
DECLARE @Year int;
DECLARE @Prefix nvarchar(20);
DECLARE @Next int;
DECLARE @NewReferenceNumber nvarchar(120);

DECLARE stockOutReferences CURSOR LOCAL FAST_FORWARD FOR
SELECT ReferenceNumber
FROM (
    SELECT
        ReferenceNumber,
        MIN(TransactionDate) AS FirstTransactionDate,
        MIN(Id) AS FirstTransactionId
    FROM [InventoryTransactions]
    WHERE ReferenceNumber LIKE N'STO-[0-9][0-9][0-9][0-9]-%'
    GROUP BY ReferenceNumber
) referencesToNormalize
ORDER BY FirstTransactionDate, FirstTransactionId, ReferenceNumber;

OPEN stockOutReferences;
FETCH NEXT FROM stockOutReferences INTO @OldReferenceNumber;

WHILE @@FETCH_STATUS = 0
BEGIN
    SET @Year = TRY_CONVERT(int, SUBSTRING(@OldReferenceNumber, 5, 4));

    IF @Year IS NOT NULL
    BEGIN
        SET @Prefix = CONCAT(N'STK-', @Year, N'-');

        SELECT @Next = ISNULL(MAX(NumberPart), 0) + 1
        FROM (
            SELECT TRY_CONVERT(int, SUBSTRING(StockNumber, LEN(@Prefix) + 1, 6)) AS NumberPart
            FROM [StockInHeaders]
            WHERE StockNumber LIKE @Prefix + N'[0-9][0-9][0-9][0-9][0-9][0-9]'
            UNION ALL
            SELECT TRY_CONVERT(int, SUBSTRING(ReferenceNumber, LEN(@Prefix) + 1, 6)) AS NumberPart
            FROM [InventoryTransactions]
            WHERE ReferenceNumber LIKE @Prefix + N'[0-9][0-9][0-9][0-9][0-9][0-9]'
            UNION ALL
            SELECT TRY_CONVERT(int, SUBSTRING(NewReferenceNumber, LEN(@Prefix) + 1, 6)) AS NumberPart
            FROM @Mappings
            WHERE NewReferenceNumber LIKE @Prefix + N'[0-9][0-9][0-9][0-9][0-9][0-9]'
        ) existingNumbers
        WHERE NumberPart IS NOT NULL;

        SET @NewReferenceNumber = CONCAT(@Prefix, FORMAT(@Next, N'000000'));

        WHILE EXISTS (SELECT 1 FROM [StockInHeaders] WHERE StockNumber = @NewReferenceNumber)
            OR EXISTS (SELECT 1 FROM [InventoryTransactions] WHERE ReferenceNumber = @NewReferenceNumber)
            OR EXISTS (SELECT 1 FROM @Mappings WHERE NewReferenceNumber = @NewReferenceNumber)
        BEGIN
            SET @Next += 1;
            SET @NewReferenceNumber = CONCAT(@Prefix, FORMAT(@Next, N'000000'));
        END

        INSERT INTO @Mappings (OldReferenceNumber, NewReferenceNumber)
        VALUES (@OldReferenceNumber, @NewReferenceNumber);
    END

    FETCH NEXT FROM stockOutReferences INTO @OldReferenceNumber;
END

CLOSE stockOutReferences;
DEALLOCATE stockOutReferences;

UPDATE transactionRows
SET ReferenceNumber = mappings.NewReferenceNumber
FROM [InventoryTransactions] transactionRows
INNER JOIN @Mappings mappings ON mappings.OldReferenceNumber = transactionRows.ReferenceNumber;
""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // This migration intentionally does not reverse generated stock references.
            // Reversing would be unsafe once new transactions have been created.
        }
    }
}
