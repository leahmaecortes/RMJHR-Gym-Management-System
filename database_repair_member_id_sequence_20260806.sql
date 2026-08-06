SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRANSACTION;

DECLARE @PreserveMemberId int;

SELECT TOP (1) @PreserveMemberId = Id
FROM dbo.Members
WHERE FirstName = N'Leah'
  AND LastName = N'Cortes'
  AND IsActive = 1
ORDER BY Id DESC;

IF @PreserveMemberId IS NULL
    THROW 52000, 'No active Leah Cortes member record was found to preserve.', 1;

DECLARE @DeletedMembers table
(
    Id int NOT NULL,
    MemberCode nvarchar(30) NOT NULL,
    FirstName nvarchar(100) NOT NULL,
    LastName nvarchar(100) NOT NULL
);

INSERT @DeletedMembers (Id, MemberCode, FirstName, LastName)
SELECT Id, MemberCode, FirstName, LastName
FROM dbo.Members
WHERE Id <> @PreserveMemberId;

UPDATE dbo.Members
SET CurrentMembershipId = NULL
WHERE Id <> @PreserveMemberId;

DELETE FROM dbo.Attendance
WHERE MemberId <> @PreserveMemberId;

DELETE p
FROM dbo.Payments p
WHERE p.MemberId <> @PreserveMemberId;

DELETE mm
FROM dbo.MemberMemberships mm
WHERE mm.MemberId <> @PreserveMemberId;

DELETE FROM dbo.Members
WHERE Id <> @PreserveMemberId;

UPDATE dbo.Members
SET MemberCode = N'MBR-0001'
WHERE Id = @PreserveMemberId;

IF OBJECT_ID(N'dbo.MemberNumberSequence', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MemberNumberSequence
    (
        SequenceName nvarchar(50) NOT NULL CONSTRAINT PK_MemberNumberSequence PRIMARY KEY,
        NextValue int NOT NULL
    );
END;

MERGE dbo.MemberNumberSequence AS target
USING (SELECT N'MemberCode' AS SequenceName, 2 AS NextValue) AS source
    ON target.SequenceName = source.SequenceName
WHEN MATCHED THEN
    UPDATE SET NextValue = source.NextValue
WHEN NOT MATCHED THEN
    INSERT (SequenceName, NextValue) VALUES (source.SequenceName, source.NextValue);

IF OBJECT_ID(N'dbo.__EFMigrationsHistory', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM dbo.__EFMigrationsHistory WHERE MigrationId = N'202608060001_AddMemberNumberSequence')
BEGIN
    INSERT dbo.__EFMigrationsHistory (MigrationId, ProductVersion)
    VALUES (N'202608060001_AddMemberNumberSequence', N'8.0.23');
END;

SELECT Id, MemberCode, FirstName, LastName
FROM @DeletedMembers
ORDER BY Id;

SELECT SequenceName, NextValue
FROM dbo.MemberNumberSequence
WHERE SequenceName = N'MemberCode';

SELECT Id, MemberCode, FirstName, LastName, IsActive
FROM dbo.Members
WHERE Id = @PreserveMemberId;

COMMIT TRANSACTION;
