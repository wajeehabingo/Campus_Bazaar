
USE [db90758];
GO

SET NOCOUNT ON;

PRINT 'Starting database integrity tests...';

-- 1. Verify required departments.
IF (
    SELECT COUNT(*)
    FROM dbo.Departments
    WHERE DepartmentCode IN ('DS', 'SE', 'BDA', 'APC')
) <> 4
BEGIN
    THROW 50001, 'Expected departments are missing or duplicated.', 1;
END;

-- 2. Verify temporary course code is available.
IF EXISTS (
    SELECT 1
    FROM dbo.Courses
    WHERE CourseCode = N'TEST-FK-999'
)
BEGIN
    THROW 50002, 'Temporary course code already exists.', 1;
END;

DECLARE @DepartmentId INT;

SELECT @DepartmentId = DepartmentId
FROM dbo.Departments
WHERE DepartmentCode = 'DS';

IF @DepartmentId IS NULL
BEGIN
    THROW 50003, 'DS department was not found.', 1;
END;

BEGIN TRY
    BEGIN TRANSACTION;

    -- 3. Test Course Department foreign key.
    PRINT '3. Testing Course Department foreign key...';

    DECLARE @Blocked BIT = 0;

    BEGIN TRY
        INSERT INTO dbo.Courses
            (CourseCode, CourseName, DepartmentId)
        VALUES
            (N'TEST-FK-999', N'Invalid Test Course', 999999);
    END TRY
    BEGIN CATCH
        SET @Blocked = 1;
        PRINT 'PASS: Invalid department reference rejected.';
    END CATCH;

    IF @Blocked = 0
    BEGIN
        THROW 50004, 'Foreign key test failed.', 1;
    END;


    -- 4. Test unique DepartmentCode.
    PRINT '4. Testing unique DepartmentCode...';

    SET @Blocked = 0;

    BEGIN TRY
        INSERT INTO dbo.Departments
            (DepartmentCode, DepartmentName)
        VALUES
            ('APC', N'Duplicate Test Department');
    END TRY
    BEGIN CATCH
        SET @Blocked = 1;
        PRINT 'PASS: Duplicate department code rejected.';
    END CATCH;

    IF @Blocked = 0
    BEGIN
        THROW 50005, 'Unique department test failed.', 1;
    END;


    -- 5. Test invalid User AccountStatus.
    PRINT '5. Testing invalid User AccountStatus...';

    SET @Blocked = 0;

    BEGIN TRY
        INSERT INTO dbo.Users
            (FullName, RegistrationNumber, Email, PasswordHash,
             DepartmentId, AccountStatus)
        VALUES
            (N'Invalid Status Test',
             N'TEST-STATUS-01',
             N'invalid.status.test@campusbazaar.edu',
             N'TEST-HASH',
             @DepartmentId,
             N'OnVacation');
    END TRY
    BEGIN CATCH
        SET @Blocked = 1;
        PRINT 'PASS: Invalid account status rejected.';
    END CATCH;

    IF @Blocked = 0
    BEGIN
        THROW 50006, 'AccountStatus test failed.', 1;
    END;


    -- 6. Test default User AccountStatus.
    PRINT '6. Testing default User AccountStatus...';

    INSERT INTO dbo.Users
        (FullName, RegistrationNumber, Email, PasswordHash, DepartmentId)
    VALUES
        (N'Integrity Test Student',
         N'TEST-INT-01',
         N'integrity.student.test@campusbazaar.edu',
         N'TEST-HASH',
         @DepartmentId);

    IF NOT EXISTS (
        SELECT 1
        FROM dbo.Users
        WHERE RegistrationNumber = N'TEST-INT-01'
          AND AccountStatus = N'Pending'
    )
    BEGIN
        THROW 50007, 'User AccountStatus default is not Pending.', 1;
    END;

    PRINT 'PASS: New users default to Pending.';


    -- 7. Test invalid Mentor AvailabilityStatus.
    PRINT '7. Testing invalid Mentor AvailabilityStatus...';

    SET @Blocked = 0;

    BEGIN TRY
        INSERT INTO dbo.Mentors
            (DepartmentId, FullName, Email, AvailabilityStatus)
        VALUES
            (@DepartmentId,
             N'Invalid Mentor Test',
             N'invalid.status.test@campusbazaar.edu',
             N'OnVacation');
    END TRY
    BEGIN CATCH
        SET @Blocked = 1;
        PRINT 'PASS: Invalid mentor availability rejected.';
    END CATCH;

    IF @Blocked = 0
    BEGIN
        THROW 50008, 'Mentor AvailabilityStatus test failed.', 1;
    END;


    -- 8. Test default Mentor AvailabilityStatus.
    PRINT '8. Testing default Mentor AvailabilityStatus...';

    INSERT INTO dbo.Mentors
        (DepartmentId, FullName, Email)
    VALUES
        (@DepartmentId,
         N'Integrity Test Mentor',
         N'integrity.mentor.test@campusbazaar.edu');

    IF NOT EXISTS (
        SELECT 1
        FROM dbo.Mentors
        WHERE Email = N'integrity.mentor.test@campusbazaar.edu'
          AND AvailabilityStatus = N'Available'
    )
    BEGIN
        THROW 50009, 'Mentor AvailabilityStatus default is not Available.', 1;
    END;

    PRINT 'PASS: New mentors default to Available.';


    -- 9. Display foreign key rules.
    PRINT '9. Checking foreign key delete/update rules...';

    SELECT
        OBJECT_NAME(fk.parent_object_id) AS TableName,
        fk.name AS ForeignKeyName,
        fk.delete_referential_action_desc AS OnDelete,
        fk.update_referential_action_desc AS OnUpdate
    FROM sys.foreign_keys AS fk
    ORDER BY
        TableName,
        ForeignKeyName;


    -- Roll back all test insertions.
    ROLLBACK TRANSACTION;

    PRINT 'SUCCESS: All integrity tests passed.';
    PRINT 'All test data was rolled back.';

END TRY
BEGIN CATCH

    IF XACT_STATE() <> 0
    BEGIN
        ROLLBACK TRANSACTION;
    END;

    PRINT 'INTEGRITY TEST FAILED:';
    PRINT ERROR_MESSAGE();

    THROW;

END CATCH;
GO
