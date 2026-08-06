SET XACT_ABORT ON;
SET NOCOUNT ON;

DECLARE @SubscriptionMembershipTypeId int =
(
    SELECT TOP (1) Id
    FROM dbo.MembershipTypes
    WHERE PlanCategory = N'Subscription'
      AND IsActive = 1
    ORDER BY Id
);

IF @SubscriptionMembershipTypeId IS NULL
    THROW 52010, 'No active subscription membership type is available for verification.', 1;

DECLARE @SubscriptionName nvarchar(100);
DECLARE @SubscriptionPrice decimal(18,2);
DECLARE @SubscriptionDurationValue int;
DECLARE @SubscriptionDurationUnit nvarchar(20);

SELECT
    @SubscriptionName = Name,
    @SubscriptionPrice = Price,
    @SubscriptionDurationValue = DurationValue,
    @SubscriptionDurationUnit = DurationUnit
FROM dbo.MembershipTypes
WHERE Id = @SubscriptionMembershipTypeId;

SELECT Id, MemberCode, FirstName, LastName
FROM dbo.Members
ORDER BY Id;

SELECT SequenceName, NextValue
FROM dbo.MemberNumberSequence
WHERE SequenceName = N'MemberCode';

DECLARE @Created table
(
    StepLabel nvarchar(20) NOT NULL,
    MemberId int NOT NULL,
    MemberCode nvarchar(30) NOT NULL
);

BEGIN TRANSACTION;

DECLARE @Step int = 1;
WHILE @Step <= 2
BEGIN
    DECLARE @sequenceNumber int;
    DECLARE @reserved table (SequenceNumber int NOT NULL);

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
        CASE @SubscriptionDurationUnit
            WHEN N'Day' THEN DATEADD(day, @SubscriptionDurationValue - 1, @StartDate)
            WHEN N'Week' THEN DATEADD(day, (@SubscriptionDurationValue * 7) - 1, @StartDate)
            WHEN N'Month' THEN DATEADD(day, -1, DATEADD(month, @SubscriptionDurationValue, @StartDate))
            WHEN N'Year' THEN DATEADD(day, -1, DATEADD(year, @SubscriptionDurationValue, @StartDate))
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
        @MemberCode,
        N'Sequence',
        CONCAT(N'Verify', @Step),
        N'Other',
        @StartDate,
        N'0000000000',
        N'Member ID verification',
        @SubscriptionName,
        @SubscriptionMembershipTypeId,
        @StartDate,
        @ExpirationDate,
        N'Active',
        @SubscriptionPrice,
        1,
        NULL,
        @SubscriptionMembershipTypeId,
        NULL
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
        @MemberId,
        @SubscriptionMembershipTypeId,
        @SubscriptionName,
        @SubscriptionPrice,
        @StartDate,
        @ExpirationDate,
        N'Active',
        @SubscriptionPrice,
        N'Paid',
        SYSUTCDATETIME(),
        NULL,
        N'System',
        1,
        NULL,
        N''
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
        @MemberId,
        @MembershipId,
        @SubscriptionMembershipTypeId,
        @SubscriptionName,
        @SubscriptionPrice,
        N'Cash',
        GETDATE(),
        N'Paid',
        N'System',
        @SubscriptionPrice,
        N'System'
    );

    UPDATE dbo.Members
    SET CurrentMembershipId = @MembershipId
    WHERE Id = @MemberId;

    INSERT @Created (StepLabel, MemberId, MemberCode)
    VALUES (CONCAT(N'Add ', @Step), @MemberId, @MemberCode);

    SET @Step += 1;
END;

SELECT StepLabel, MemberId, MemberCode
FROM @Created
ORDER BY MemberId;

SELECT SequenceName, NextValue
FROM dbo.MemberNumberSequence
WHERE SequenceName = N'MemberCode';

ROLLBACK TRANSACTION;

BEGIN TRANSACTION;

UPDATE dbo.Members
SET CurrentMembershipId = NULL;

DELETE FROM dbo.Attendance;
DELETE FROM dbo.Payments;
DELETE FROM dbo.MemberMemberships;
DELETE FROM dbo.Members;

MERGE dbo.MemberNumberSequence AS target
USING (SELECT N'MemberCode' AS SequenceName, 1 AS NextValue) AS source
    ON target.SequenceName = source.SequenceName
WHEN MATCHED THEN
    UPDATE SET NextValue = source.NextValue
WHEN NOT MATCHED THEN
    INSERT (SequenceName, NextValue) VALUES (source.SequenceName, source.NextValue);

SELECT N'After delete-all reset' AS CheckLabel, SequenceName, NextValue
FROM dbo.MemberNumberSequence
WHERE SequenceName = N'MemberCode';

DECLARE @ResetMembershipTypeId int =
(
    SELECT TOP (1) Id
    FROM dbo.MembershipTypes
    WHERE PlanCategory = N'Subscription'
      AND IsActive = 1
    ORDER BY Id
);

DECLARE @ResetSubscriptionName nvarchar(100);
DECLARE @ResetSubscriptionPrice decimal(18,2);
DECLARE @ResetDurationValue int;
DECLARE @ResetDurationUnit nvarchar(20);

SELECT
    @ResetSubscriptionName = Name,
    @ResetSubscriptionPrice = Price,
    @ResetDurationValue = DurationValue,
    @ResetDurationUnit = DurationUnit
FROM dbo.MembershipTypes
WHERE Id = @ResetMembershipTypeId;

DECLARE @ResetMemberCode nvarchar(30) = CONCAT(N'MBR-', RIGHT(N'0000' + CONVERT(varchar(10), 1), 4));
DECLARE @ResetStartDate date = CAST(GETDATE() AS date);
DECLARE @ResetExpirationDate date =
    CASE @ResetDurationUnit
        WHEN N'Day' THEN DATEADD(day, @ResetDurationValue - 1, @ResetStartDate)
        WHEN N'Week' THEN DATEADD(day, (@ResetDurationValue * 7) - 1, @ResetStartDate)
        WHEN N'Month' THEN DATEADD(day, -1, DATEADD(month, @ResetDurationValue, @ResetStartDate))
        WHEN N'Year' THEN DATEADD(day, -1, DATEADD(year, @ResetDurationValue, @ResetStartDate))
        ELSE @ResetStartDate
    END;

INSERT dbo.Members
(
    MemberCode, FirstName, LastName, Gender, BirthDate, ContactNumber, Address,
    MembershipType, CurrentMembershipTypeId, StartDate, ExpirationDate,
    MembershipStatus, PriceSnapshot, IsActive, Photo, MembershipTypeId, CurrentMembershipId
)
VALUES
(
    @ResetMemberCode,
    N'Reset',
    N'Proof',
    N'Other',
    @ResetStartDate,
    N'0000000000',
    N'Delete-all reset verification',
    @ResetSubscriptionName,
    @ResetMembershipTypeId,
    @ResetStartDate,
    @ResetExpirationDate,
    N'Active',
    @ResetSubscriptionPrice,
    1,
    NULL,
    @ResetMembershipTypeId,
    NULL
);

DECLARE @ResetMemberId int = SCOPE_IDENTITY();

INSERT dbo.MemberMemberships
(
    MemberId, MembershipTypeId, MembershipTypeNameSnapshot, PriceSnapshot,
    StartDate, ExpirationDate, Status, AmountPaid, PaymentStatus,
    CreatedAt, UpdatedAt, CreatedByUserId, IsActive, CancelledAt, CancellationReason
)
VALUES
(
    @ResetMemberId,
    @ResetMembershipTypeId,
    @ResetSubscriptionName,
    @ResetSubscriptionPrice,
    @ResetStartDate,
    @ResetExpirationDate,
    N'Active',
    @ResetSubscriptionPrice,
    N'Paid',
    SYSUTCDATETIME(),
    NULL,
    N'System',
    1,
    NULL,
    N''
);

DECLARE @ResetMembershipId bigint = SCOPE_IDENTITY();

INSERT dbo.Payments
(
    MemberId, MemberMembershipId, MembershipTypeId, MembershipTypeNameSnapshot,
    Amount, PaymentType, PaymentDate, Status, ProcessedBy,
    PriceSnapshot, ProcessedByUserId
)
VALUES
(
    @ResetMemberId,
    @ResetMembershipId,
    @ResetMembershipTypeId,
    @ResetSubscriptionName,
    @ResetSubscriptionPrice,
    N'Cash',
    GETDATE(),
    N'Paid',
    N'System',
    @ResetSubscriptionPrice,
    N'System'
);

UPDATE dbo.Members
SET CurrentMembershipId = @ResetMembershipId
WHERE Id = @ResetMemberId;

SELECT N'After delete-all reset add' AS CheckLabel, @ResetMemberId AS MemberId, @ResetMemberCode AS MemberCode;

ROLLBACK TRANSACTION;
