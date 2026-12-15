-- =========================================================================
-- 09_Mentorship.sql
-- Day 10: Mentorship & Faculty Directory Schema and Seed Data
-- Target Database: CampusBazaarDb on (localdb)\MSSQLLocalDB
-- =========================================================================

USE [CampusBazaarDb];
GO

-- 1. Create Mentors table for faculty/mentorship profiles, office hours, and preferences
IF OBJECT_ID(N'dbo.Mentors', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Mentors (
        [MentorId] INT IDENTITY(1,1) NOT NULL,
        [UserId] INT NULL,
        [DepartmentId] INT NOT NULL,
        [FullName] NVARCHAR(150) NOT NULL,
        [Email] NVARCHAR(255) NOT NULL,
        [Designation] NVARCHAR(100) NULL,
        [Specialization] NVARCHAR(200) NULL,
        [OfficeHours] NVARCHAR(200) NULL,
        [AvailabilityStatus] NVARCHAR(30) NOT NULL
            CONSTRAINT [DF_Mentors_AvailabilityStatus] DEFAULT (N'Available'),
        [Preferences] NVARCHAR(MAX) NULL,
        [IsActive] BIT NOT NULL
            CONSTRAINT [DF_Mentors_IsActive] DEFAULT (1),
        [CreatedAt] DATETIME2 NOT NULL
            CONSTRAINT [DF_Mentors_CreatedAt] DEFAULT (SYSUTCDATETIME()),
        [UpdatedAt] DATETIME2 NULL,
        CONSTRAINT [PK_Mentors] PRIMARY KEY CLUSTERED ([MentorId]),
        CONSTRAINT [FK_Mentors_Users] FOREIGN KEY ([UserId])
            REFERENCES dbo.Users ([UserId]),
        CONSTRAINT [FK_Mentors_Departments] FOREIGN KEY ([DepartmentId])
            REFERENCES dbo.Departments ([DepartmentId]),
        CONSTRAINT [UQ_Mentors_Email] UNIQUE ([Email]),
        CONSTRAINT [CK_Mentors_AvailabilityStatus] CHECK ([AvailabilityStatus] IN (N'Available', N'Busy', N'Offline'))
    );
END
GO

-- 2. Index for filtering mentors by department and availability
IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_Mentors_DepartmentId_IsActive' AND object_id = OBJECT_ID(N'dbo.Mentors')
)
BEGIN
    CREATE NONCLUSTERED INDEX [IX_Mentors_DepartmentId_IsActive]
        ON [dbo].[Mentors] ([DepartmentId], [IsActive])
        INCLUDE ([FullName], [AvailabilityStatus], [OfficeHours]);
END
GO

-- 3. Seed sample teacher/mentor profiles across departments (idempotent)
DECLARE @DefaultDeptId INT = (SELECT TOP 1 [DepartmentId] FROM dbo.Departments ORDER BY [DepartmentId] ASC);

IF @DefaultDeptId IS NOT NULL
BEGIN
    IF NOT EXISTS (SELECT 1 FROM dbo.Mentors WHERE [Email] = N'dr.tariq.mentor@campusbazaar.edu')
    BEGIN
        INSERT INTO dbo.Mentors ([UserId], [DepartmentId], [FullName], [Email], [Designation], [Specialization], [OfficeHours], [AvailabilityStatus], [Preferences])
        VALUES (
            NULL,
            @DefaultDeptId,
            N'Dr. Tariq Mahmood',
            N'dr.tariq.mentor@campusbazaar.edu',
            N'Associate Professor',
            N'Machine Learning & Data Systems',
            N'Mon & Wed 02:00 PM - 04:00 PM',
            N'Available',
            N'{"prefersEmailBeforeMeeting":true,"mentorshipMode":"Office & Online"}'
        );
    END

    IF NOT EXISTS (SELECT 1 FROM dbo.Mentors WHERE [Email] = N'ms.sana.mentor@campusbazaar.edu')
    BEGIN
        INSERT INTO dbo.Mentors ([UserId], [DepartmentId], [FullName], [Email], [Designation], [Specialization], [OfficeHours], [AvailabilityStatus], [Preferences])
        VALUES (
            NULL,
            @DefaultDeptId,
            N'Ms. Sana Raza',
            N'ms.sana.mentor@campusbazaar.edu',
            N'Assistant Professor',
            N'Software Architecture & Databases',
            N'Tue & Thu 11:00 AM - 01:00 PM',
            N'Available',
            N'{"prefersEmailBeforeMeeting":false,"mentorshipMode":"In-Person"}'
        );
    END
END
GO