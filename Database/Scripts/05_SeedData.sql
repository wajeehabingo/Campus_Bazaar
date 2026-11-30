-- =========================================================================
-- 05_SeedData.sql
-- Seed data for CampusBazaarDb (idempotent so re-running won't fail)
-- Includes DS, SE, AC (Applied Computing), and BDA
-- =========================================================================

USE [CampusBazaarDb];
GO

-- 1. Departments (DS, SE, AC, BDA)
IF NOT EXISTS (SELECT 1 FROM dbo.Departments WHERE DepartmentCode = N'DS')
    INSERT INTO dbo.Departments (DepartmentCode, DepartmentName) VALUES (N'DS', N'Data Science');

IF NOT EXISTS (SELECT 1 FROM dbo.Departments WHERE DepartmentCode = N'SE')
    INSERT INTO dbo.Departments (DepartmentCode, DepartmentName) VALUES (N'SE', N'Software Engineering');

IF NOT EXISTS (SELECT 1 FROM dbo.Departments WHERE DepartmentCode = N'AC')
    INSERT INTO dbo.Departments (DepartmentCode, DepartmentName) VALUES (N'AC', N'Applied Computing');

IF NOT EXISTS (SELECT 1 FROM dbo.Departments WHERE DepartmentCode = N'BDA')
    INSERT INTO dbo.Departments (DepartmentCode, DepartmentName) VALUES (N'BDA', N'Business Data Analytics');
GO

-- 2. Users (including DS, SE, AC, and Admin)
DECLARE @DsDeptId INT = (SELECT DepartmentId FROM dbo.Departments WHERE DepartmentCode = N'DS');
DECLARE @SeDeptId INT = (SELECT DepartmentId FROM dbo.Departments WHERE DepartmentCode = N'SE');
DECLARE @AcDeptId INT = (SELECT DepartmentId FROM dbo.Departments WHERE DepartmentCode = N'AC');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-04')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Wajeeha Tariq', N'2025-DS-04', N'wajeeha@uet.edu.pk', N'SEED_HASH_PLACEHOLDER_1', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-14')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Momina Khan', N'2025-DS-14', N'momina@uet.edu.pk', N'SEED_HASH_PLACEHOLDER_2', N'Student', @DsDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'2025-AC-01')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'Sample AC Student', N'2025-AC-01', N'ac.student@uet.edu.pk', N'SEED_HASH_AC_1', N'Student', @AcDeptId, N'Active');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE RegistrationNumber = N'ADMIN-01')
    INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus)
    VALUES (N'System Admin', N'ADMIN-01', N'admin@uet.edu.pk', N'SEED_HASH_ADMIN_PLACEHOLDER', N'Admin', @SeDeptId, N'Active');
GO

-- 3. Courses (including DS, SE, AC, and BDA)
DECLARE @DsDeptId INT = (SELECT DepartmentId FROM dbo.Departments WHERE DepartmentCode = N'DS');
DECLARE @SeDeptId INT = (SELECT DepartmentId FROM dbo.Departments WHERE DepartmentCode = N'SE');
DECLARE @AcDeptId INT = (SELECT DepartmentId FROM dbo.Departments WHERE DepartmentCode = N'AC');
DECLARE @BdaDeptId INT = (SELECT DepartmentId FROM dbo.Departments WHERE DepartmentCode = N'BDA');

IF NOT EXISTS (SELECT 1 FROM dbo.Courses WHERE CourseCode = N'CSC-200')
    INSERT INTO dbo.Courses (CourseCode, CourseName, DepartmentId) VALUES (N'CSC-200', N'Data Structures and Algorithms', @DsDeptId);

IF NOT EXISTS (SELECT 1 FROM dbo.Courses WHERE CourseCode = N'SE-301')
    INSERT INTO dbo.Courses (CourseCode, CourseName, DepartmentId) VALUES (N'SE-301', N'Software Engineering Principles', @SeDeptId);

IF NOT EXISTS (SELECT 1 FROM dbo.Courses WHERE CourseCode = N'AC-101')
    INSERT INTO dbo.Courses (CourseCode, CourseName, DepartmentId) VALUES (N'AC-101', N'Introduction to Applied Computing', @AcDeptId);

IF NOT EXISTS (SELECT 1 FROM dbo.Courses WHERE CourseCode = N'BDA-101')
    INSERT INTO dbo.Courses (CourseCode, CourseName, DepartmentId) VALUES (N'BDA-101', N'Introduction to Business Data Analytics', @BdaDeptId);
GO

-- 4. Published Resources (Valid FKs, Status = 'Published', relative StorageKey, FileSize <= 1048576)
DECLARE @User1Id INT = (SELECT UserId FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-04');
DECLARE @User2Id INT = (SELECT UserId FROM dbo.Users WHERE RegistrationNumber = N'2025-DS-14');
DECLARE @UserAcId INT = (SELECT UserId FROM dbo.Users WHERE RegistrationNumber = N'2025-AC-01');
DECLARE @Csc200Id INT = (SELECT CourseId FROM dbo.Courses WHERE CourseCode = N'CSC-200');
DECLARE @Se301Id INT = (SELECT CourseId FROM dbo.Courses WHERE CourseCode = N'SE-301');
DECLARE @Ac101Id INT = (SELECT CourseId FROM dbo.Courses WHERE CourseCode = N'AC-101');

IF NOT EXISTS (SELECT 1 FROM dbo.Resources WHERE Title = N'Introduction to Database Systems')
    INSERT INTO dbo.Resources (Title, Description, StorageKey, FileType, FileSize, FileHash, CourseId, UploadedByUserId, [Status])
    VALUES (
        N'Introduction to Database Systems',
        N'Lecture notes on relational schema design and SQL queries.',
        N'uploads/resources/db_intro.pdf',
        N'PDF',
        524288,
        N'E3B0C44298FC1C149AFBF4C8996FB92427AE41E4649B934CA495991B7852B855',
        @Csc200Id,
        @User1Id,
        N'Published'
    );

IF NOT EXISTS (SELECT 1 FROM dbo.Resources WHERE Title = N'Software Architecture & Design Patterns')
    INSERT INTO dbo.Resources (Title, Description, StorageKey, FileType, FileSize, FileHash, CourseId, UploadedByUserId, [Status])
    VALUES (
        N'Software Architecture & Design Patterns',
        N'Summary slides covering layered architecture and DTO projections.',
        N'uploads/resources/se_architecture.pdf',
        N'PDF',
        262144,
        N'8F434346648F6B96DF89DDA901C5176B10A6D83961DD3C1AC88B59B2DC327AA4',
        @Se301Id,
        @User2Id,
        N'Published'
    );

IF NOT EXISTS (SELECT 1 FROM dbo.Resources WHERE Title = N'Applied Computing Foundations')
    INSERT INTO dbo.Resources (Title, Description, StorageKey, FileType, FileSize, FileHash, CourseId, UploadedByUserId, [Status])
    VALUES (
        N'Applied Computing Foundations',
        N'Introductory notes for Applied Computing students.',
        N'uploads/resources/ac_foundations.pdf',
        N'PDF',
        131072,
        N'4B227777D4DD1FC61C6F884F48641D02B4D121D3FD328CB08B5531FCACDABF8A',
        @Ac101Id,
        @UserAcId,
        N'Published'
    );
GO