using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RJHMR_Gym_Management_System.Data;

#nullable disable

namespace RJHMR_Gym_Management_System.Data.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("202607170001_AddEquipmentCategories")]
public partial class AddEquipmentCategories : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(@"
IF OBJECT_ID(N'dbo.EquipmentCategories', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.EquipmentCategories
    (
        CategoryId int IDENTITY(1,1) NOT NULL,
        CategoryName nvarchar(100) NOT NULL,
        IsActive bit NOT NULL CONSTRAINT DF_EquipmentCategories_IsActive DEFAULT (1),
        IsDeleted bit NOT NULL CONSTRAINT DF_EquipmentCategories_IsDeleted DEFAULT (0),
        CONSTRAINT PK_EquipmentCategories PRIMARY KEY (CategoryId)
    );
    CREATE UNIQUE INDEX IX_EquipmentCategories_CategoryName ON dbo.EquipmentCategories(CategoryName);
END;

SET IDENTITY_INSERT dbo.EquipmentCategories ON;
MERGE dbo.EquipmentCategories AS target
USING (VALUES
    (1, N'Cardio Equipment'), (2, N'Strength Equipment'), (3, N'Free Weights'),
    (4, N'Resistance Equipment'), (5, N'Functional Training Equipment'),
    (6, N'Flexibility and Mobility Equipment'), (7, N'Gym Accessories')
) AS source(CategoryId, CategoryName)
ON target.CategoryId = source.CategoryId
WHEN NOT MATCHED THEN INSERT (CategoryId, CategoryName, IsActive, IsDeleted)
VALUES (source.CategoryId, source.CategoryName, 1, 0);
SET IDENTITY_INSERT dbo.EquipmentCategories OFF;

IF COL_LENGTH(N'dbo.Equipment', N'CategoryId') IS NULL
    ALTER TABLE dbo.Equipment ADD CategoryId int NULL;
");

        migrationBuilder.Sql(@"

IF COL_LENGTH(N'dbo.Equipment', N'Category') IS NOT NULL
BEGIN
    UPDATE equipment
    SET CategoryId = COALESCE(category.CategoryId,
        CASE
            WHEN equipment.EquipmentName LIKE N'%tread%' OR equipment.EquipmentName LIKE N'%bike%' OR equipment.EquipmentName LIKE N'%ellipt%' THEN 1
            WHEN equipment.EquipmentName LIKE N'%dumbbell%' OR equipment.EquipmentName LIKE N'%barbell%' OR equipment.EquipmentName LIKE N'%weight%' THEN 3
            WHEN equipment.EquipmentName LIKE N'%band%' OR equipment.EquipmentName LIKE N'%resistance%' THEN 4
            WHEN equipment.EquipmentName LIKE N'%mat%' OR equipment.EquipmentName LIKE N'%roller%' THEN 6
            WHEN equipment.EquipmentName LIKE N'%bench%' OR equipment.EquipmentName LIKE N'%machine%' OR equipment.EquipmentName LIKE N'%cable%' THEN 2
            ELSE 7
        END)
    FROM dbo.Equipment equipment
    LEFT JOIN dbo.EquipmentCategories category ON category.CategoryName = equipment.Category
    WHERE equipment.CategoryId IS NULL;
END;

UPDATE dbo.Equipment SET CategoryId = 7 WHERE CategoryId IS NULL;
ALTER TABLE dbo.Equipment ALTER COLUMN CategoryId int NOT NULL;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Equipment_CategoryId' AND object_id = OBJECT_ID(N'dbo.Equipment'))
    CREATE INDEX IX_Equipment_CategoryId ON dbo.Equipment(CategoryId);

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Equipment_EquipmentCategories_CategoryId')
    ALTER TABLE dbo.Equipment WITH CHECK ADD CONSTRAINT FK_Equipment_EquipmentCategories_CategoryId
        FOREIGN KEY (CategoryId) REFERENCES dbo.EquipmentCategories(CategoryId);

IF COL_LENGTH(N'dbo.Equipment', N'Category') IS NOT NULL
BEGIN
    DECLARE @defaultConstraint sysname;
    SELECT @defaultConstraint = dc.name
    FROM sys.default_constraints dc
    JOIN sys.columns c ON c.default_object_id = dc.object_id
    WHERE dc.parent_object_id = OBJECT_ID(N'dbo.Equipment') AND c.name = N'Category';
    IF @defaultConstraint IS NOT NULL EXEC(N'ALTER TABLE dbo.Equipment DROP CONSTRAINT [' + @defaultConstraint + N']');
    ALTER TABLE dbo.Equipment DROP COLUMN Category;
END;
");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(@"
IF COL_LENGTH(N'dbo.Equipment', N'Category') IS NULL
    ALTER TABLE dbo.Equipment ADD Category nvarchar(80) NOT NULL CONSTRAINT DF_Equipment_Category DEFAULT (N'Gym Accessories') WITH VALUES;
UPDATE equipment SET Category = category.CategoryName
FROM dbo.Equipment equipment JOIN dbo.EquipmentCategories category ON category.CategoryId = equipment.CategoryId;
IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Equipment_EquipmentCategories_CategoryId')
    ALTER TABLE dbo.Equipment DROP CONSTRAINT FK_Equipment_EquipmentCategories_CategoryId;
IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Equipment_CategoryId' AND object_id = OBJECT_ID(N'dbo.Equipment'))
    DROP INDEX IX_Equipment_CategoryId ON dbo.Equipment;
IF COL_LENGTH(N'dbo.Equipment', N'CategoryId') IS NOT NULL ALTER TABLE dbo.Equipment DROP COLUMN CategoryId;
IF OBJECT_ID(N'dbo.EquipmentCategories', N'U') IS NOT NULL DROP TABLE dbo.EquipmentCategories;
");
    }
}
