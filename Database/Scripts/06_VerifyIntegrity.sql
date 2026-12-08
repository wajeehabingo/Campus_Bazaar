-- =========================================================================
-- 06_VerifyIntegrity.sql
-- Day 12: Database Unit Testing & Constraint Integrity Checks
-- Target Database: CampusBazaarDb on (localdb)\MSSQLLocalDB
-- Departments: DS, SE, BDA, APC
-- =========================================================================

USE [CampusBazaarDb];
GO

SET NOCOUNT ON;

PRINT '=== 1. VERIFYING CORE ACADEMIC DEPARTMENTS (DS, SE, BDA, APC) ===';
SELECT
    [DepartmentId],
    [DepartmentCode],
    [DepartmentName]
FROM dbo.Departments
WHERE [DepartmentCode] IN (N'DS', N'SE', N'BDA', N'APC')
ORDER BY [DepartmentCode];

DECLARE @DeptCount INT = (
    SELECT COUNT(*)
    FROM dbo.Departments
    WHERE [DepartmentCode] IN (N'DS', N'SE', N'BDA', N'APC')
);
PRINT 'Matched target academic departments (DS, SE, BDA, APC): ' + CAST(@DeptCount AS NVARCHAR(10));

-- Ensure all 4 target departments exist so downstream FK tests have a clean baseline
IF NOT EXISTS (SELECT 1 FROM dbo.Departments WHERE [DepartmentCode] = N'DS')
    INSERT INTO dbo.Departments ([DepartmentCode], [DepartmentName]) VALUES (N'DS', N'Data Science');
IF NOT EXISTS (SELECT 1 FROM dbo.Departments WHERE [DepartmentCode] = N'SE')
    INSERT INTO dbo.Departments ([DepartmentCode], [DepartmentName]) VALUES (N'SE', N'Software Engineering');
IF NOT EXISTS (SELECT 1 FROM dbo.Departments WHERE [DepartmentCode] = N'BDA')
    INSERT INTO dbo.Departments ([DepartmentCode], [DepartmentName]) VALUES (N'BDA', N'Business Data Analytics');
IF NOT EXISTS (SELECT 1 FROM dbo.Departments WHERE [DepartmentCode] = N'APC')
    INSERT INTO dbo.Departments ([DepartmentCode], [DepartmentName]) VALUES (N'APC', N'Applied Computing');

-- -------------------------------------------------------------------------
PRINT '=== 2. TESTING FOREIGN KEY CONSTRAINT ENFORCEMENT ===';
BEGIN TRY
    INSERT INTO dbo.Courses ([CourseCode], [CourseName], [DepartmentId])
    VALUES (N'TEST-FK-999', N'Invalid FK Course', 999999);

    PRINT 'FAIL: Foreign key check did not block invalid DepartmentId on dbo.Courses.';
END TRY
BEGIN CATCH
    PRINT 'PASS: Blocked invalid DepartmentId on dbo.Courses -> ' + ERROR_MESSAGE();
END CATCH;

-- -------------------------------------------------------------------------
PRINT '=== 3. TESTING UNIQUE CONSTRAINT ENFORCEMENT ===';
<<<<<<< HEAD
=======
DECLARE @ValidDeptId INT = (SELECT TOP 1 [DepartmentId] FROM dbo.Departments WHERE [DepartmentCode] IN (N'DS', N'SE', N'BDA', N'APC') ORDER BY [DepartmentId] ASC);

>>>>>>> 4279d43e93d4b2aba2e21aca11fc52dadc91d63f
BEGIN TRY
    INSERT INTO dbo.Departments ([DepartmentCode], [DepartmentName])
    VALUES (N'APC', N'Duplicate Applied Computing');

    PRINT 'FAIL: Unique constraint did not block duplicate DepartmentCode.';
END TRY
BEGIN CATCH
    PRINT 'PASS: Blocked duplicate DepartmentCode -> ' + ERROR_MESSAGE();
END CATCH;

-- -------------------------------------------------------------------------
<<<<<<< HEAD
PRINT '=== 4. TESTING CHECK & DEFAULT CONSTRAINTS ON dbo.Users + CLEANUP ===';
DECLARE @ValidDeptId INT = (
    SELECT TOP 1 [DepartmentId]
    FROM dbo.Departments
    WHERE [DepartmentCode] IN (N'DS', N'SE', N'BDA', N'APC')
    ORDER BY [DepartmentId] ASC
);
DECLARE @TestUserId INT;

BEGIN TRY
    INSERT INTO dbo.Users ([FullName], [RegistrationNumber], [Email], [PasswordHash], [DepartmentId], [AccountStatus])
    VALUES (N'Invalid Status User', N'TEST-STATUS-01', N'invalid.status.test@campusbazaar.edu', N'TEST_HASH', @ValidDeptId, N'OnVacation');

    PRINT 'FAIL: Check constraint did not block invalid AccountStatus.';
END TRY
BEGIN CATCH
    PRINT 'PASS: Blocked invalid AccountStatus -> ' + ERROR_MESSAGE();
END CATCH;

INSERT INTO dbo.Users ([FullName], [RegistrationNumber], [Email], [PasswordHash], [DepartmentId])
VALUES (N'Integrity Test Student', N'TEST-INT-01', N'integrity.student.test@campusbazaar.edu', N'TEST_HASH', @ValidDeptId);

SET @TestUserId = SCOPE_IDENTITY();

SELECT
    [UserId],
    [FullName],
    [Role],
    [AccountStatus],
    [CreatedAt]
FROM dbo.Users
WHERE [UserId] = @TestUserId;

DELETE FROM dbo.Users WHERE [UserId] = @TestUserId;
=======
PRINT '=== 4. TESTING CHECK & DEFAULT CONSTRAINTS + CLEANUP ===';
DECLARE @TestMentorId INT;

BEGIN TRY
    INSERT INTO dbo.Mentors ([DepartmentId], [FullName], [Email], [AvailabilityStatus])
    VALUES (@ValidDeptId, N'Invalid Status Mentor', N'invalid.status.test@campusbazaar.edu', N'OnVacation');

    PRINT 'FAIL: Check constraint did not block invalid AvailabilityStatus.';
END TRY
BEGIN CATCH
    PRINT 'PASS: Blocked invalid AvailabilityStatus -> ' + ERROR_MESSAGE();
END CATCH;

INSERT INTO dbo.Mentors ([DepartmentId], [FullName], [Email])
VALUES (@ValidDeptId, N'Integrity Test Mentor', N'integrity.mentor.test@campusbazaar.edu');

SET @TestMentorId = SCOPE_IDENTITY();

SELECT
    [MentorId],
    [FullName],
    [AvailabilityStatus],
    [IsActive],
    [CreatedAt]
FROM dbo.Mentors
WHERE [MentorId] = @TestMentorId;

DELETE FROM dbo.Mentors WHERE [MentorId] = @TestMentorId;
>>>>>>> 4279d43e93d4b2aba2e21aca11fc52dadc91d63f

-- -------------------------------------------------------------------------
PRINT '=== 5. CHECKING FOREIGN KEY CASCADE / NO-ACTION RULES ON SCHEMA ===';
SELECT
    fk.name AS [ForeignKeyName],
    OBJECT_NAME(fk.parent_object_id) AS [ChildTable],
    OBJECT_NAME(fk.referenced_object_id) AS [ParentTable],
    fk.delete_referential_action_desc AS [OnDeleteAction],
    fk.update_referential_action_desc AS [OnUpdateAction]
FROM sys.foreign_keys AS fk
ORDER BY [ChildTable], [ForeignKeyName];
GO