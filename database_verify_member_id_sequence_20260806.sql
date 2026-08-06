SET XACT_ABORT ON;
SET NOCOUNT ON;

DECLARE @MembershipTypeId int =
(
    SELECT TOP (1) Id
    FROM dbo.MembershipTypes
    WHERE PlanCategory = N'Subscription'
      AND IsActive = 1
    ORDER BY Id
);

IF @MembershipTypeId IS NULL
    THROW 52010, 'No active subscription membership type is available for verification.', 1;

DECLARE @Price decimal(18,2);
DECLARE @DurationValue int;
DECLARE @DurationUnit nvarchar(20);
DECLARE @MembershipTypeName nvarchar(100);

SELECT
    @Price = Price,
    @DurationValue = DurationValue,
    @DurationUnit = DurationUnit,
    @MembershipTypeName = Name
FROM dbo.MembershipTypes
WHERE Id = @MembershipTypeId;

DECLARE @Created table
(
    MemberId int NOT NULL,
    MemberCode nvarchar(30) NOT NULL,
    FirstName nvarchar(100) NOT NULL,
    LastName nvarchar(100) NOT NULL,
    MembershipId bigint NOT NULL,
    PaymentId int NOT NULL
);

DECLARE @i int = 2;

WHILE @i <= 3
BEGIN
    BEGIN TRANSACTION;

    DECLARE @reserved table (SequenceNumber int NOT NULL);
    DECLARE @sequenceNumber int;

    UPDATE dbo.MemberNumberSequence WITH (UPDLOCK, HOLDLOCK)
    SET NextValue = NextValue + 1
    OUTPUT deleted.NextValue INTO @reserved
    WHERE SequenceName = N'MemberCode';

    SELECT @sequenceNumber = SequenceNumber FROM @reserved;

    IF @sequenceNumber IS NULL
        THROW 52011, 'Unable to reserve the next Member ID.', 1;

    DECLARE @MemberCode nvarchar(30) = CONCAT(N'MBR-', RIGHT(N'0000' + CONVERT(varchar(10), @sequenceNumber), 4));
    DECLARE @StartDate date = CAST(GETDATE() AS date);
    DECLARE @ExpirationDate date =
        CASE @DurationUnit
            WHEN N'Day' THEN DATEADD(day, @DurationValue - 1, @StartDate)
            WHEN N'Week' THEN DATEADD(day, (@DurationValue * 7) - 1, @StartDate)
            WHEN N'Month' THEN DATEADD(day, -1, DATEADD(month, @DurationValue, @StartDate))
            WHEN N'Year' THEN DATEADD(day, -1, DATEADD(year, @DurationValue, @StartDate))
            ELSE @StartDate
        END;

    INSERT dbo.Members
    (
        MemberCode, FirstName, LastName, Gender, BirthDate, ContactNumber, Address,
        MembershipType, CurrentMembershipTypeId, StartDate, ExpirationDate,
        MembershipStatus, PriceSnapshot, IsActive, Photo, MembershipTypeId, CurrentMembershipId
    )
    VALUES
    (
        @MemberCode, N'Sequence', CONCAT(N'Test', @i), N'Other', @StartDate, N'0000000000', N'Development verification',
        @MembershipTypeName, @MembershipTypeId, @StartDate, @ExpirationDate,
        N'Active', @Price, 1, NULL, @MembershipTypeId, NULL
    );

    DECLARE @MemberId int = SCOPE_IDENTITY();

    INSERT dbo.MemberMemberships
    (
        MemberId, MembershipTypeId, MembershipTypeNameSnapshot, PriceSnapshot,
        StartDate, ExpirationDate, Status, AmountPaid, PaymentStatus,
        CreatedAt, UpdatedAt, CreatedByUserId, IsActive, CancelledAt, CancellationReason
    )
    VALUES
    (
        @MemberId, @MembershipTypeId, @MembershipTypeName, @Price,
        @StartDate, @ExpirationDate, N'Active', @Price, N'Paid',
        SYSUTCDATETIME(), NULL, N'System', 1, NULL, N''
    );

    DECLARE @MembershipId bigint = SCOPE_IDENTITY();

    INSERT dbo.Payments
    (
        MemberId, MemberMembershipId, MembershipTypeId, MembershipTypeNameSnapshot,
        Amount, PaymentType, PaymentDate, Status, ProcessedBy,
        PriceSnapshot, ProcessedByUserId
    )
    VALUES
    (
        @MemberId, @MembershipId, @MembershipTypeId, @MembershipTypeName,
        @Price, N'Cash', GETDATE(), N'Paid', N'System',
        @Price, N'System'
    );

    DECLARE @PaymentId int = SCOPE_IDENTITY();

    UPDATE dbo.Members
    SET CurrentMembershipId = @MembershipId
    WHERE Id = @MemberId;

    INSERT @Created (MemberId, MemberCode, FirstName, LastName, MembershipId, PaymentId)
    VALUES (@MemberId, @MemberCode, N'Sequence', CONCAT(N'Test', @i), @MembershipId, @PaymentId);

    COMMIT TRANSACTION;

    SET @i += 1;
END;

SELECT MemberId, MemberCode, FirstName, LastName, MembershipId, PaymentId
FROM @Created
ORDER BY MemberId;

SELECT SequenceName, NextValue
FROM dbo.MemberNumberSequence
WHERE SequenceName = N'MemberCode';
