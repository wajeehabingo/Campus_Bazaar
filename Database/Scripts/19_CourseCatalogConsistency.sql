
/*
    19_CourseCatalogConsistency.sql

    Canonicalizes the DSA course code and ensures the current
    Data Science course catalog exists.

    If both CSC-200 and CSC200 exist, resources are moved to
    CSC200 before the legacy course record is deleted.
*/

USE [db90758];
GO

SET XACT_ABORT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    -- Verify required tables
    IF OBJECT_ID(N'dbo.Departments', N'U') IS NULL
       OR OBJECT_ID(N'dbo.Courses', N'U') IS NULL
    BEGIN
        THROW 50019,
            'Departments and Courses must exist before applying this migration.',
            1;
    END;

    -- Find Data Science department
    DECLARE @DsDepartmentId INT;

    SELECT @DsDepartmentId = DepartmentId
    FROM dbo.Departments
    WHERE DepartmentCode = N'DS';

    IF @DsDepartmentId IS NULL
    BEGIN
        THROW 50020,
            'The DS department is missing. Run the department seed script first.',
            1;
    END;

    -- Identify legacy and canonical course records
    DECLARE @LegacyDsaId INT;
    DECLARE @CanonicalDsaId INT;

    SELECT @LegacyDsaId = CourseId
    FROM dbo.Courses
    WHERE CourseCode = N'CSC-200';

    SELECT @CanonicalDsaId = CourseId
    FROM dbo.Courses
    WHERE CourseCode = N'CSC200';

    -- Rename legacy course if canonical course does not exist
    IF @LegacyDsaId IS NOT NULL AND @CanonicalDsaId IS NULL
    BEGIN
        UPDATE dbo.Courses
        SET
            CourseCode = N'CSC200',
            CourseName = N'Data Structures and Algorithms (DSA)',
            DepartmentId = @DsDepartmentId
        WHERE CourseId = @LegacyDsaId;
    END
    -- If both exist, preserve resources and remove legacy course
    ELSE IF @LegacyDsaId IS NOT NULL
         AND @CanonicalDsaId IS NOT NULL
    BEGIN
        UPDATE dbo.Resources
        SET CourseId = @CanonicalDsaId
        WHERE CourseId = @LegacyDsaId;

        DELETE FROM dbo.Courses
        WHERE CourseId = @LegacyDsaId;
    END;

    -- Ensure canonical DSA course details
    UPDATE dbo.Courses
    SET
        CourseName = N'Data Structures and Algorithms (DSA)',
        DepartmentId = @DsDepartmentId
    WHERE CourseCode = N'CSC200';

    -- Define the official Data Science course catalog
    DECLARE @Catalog TABLE
    (
        CourseCode NVARCHAR(20) NOT NULL PRIMARY KEY,
        CourseName NVARCHAR(150) NOT NULL
    );

    INSERT INTO @Catalog (CourseCode, CourseName)
    VALUES
        (N'CSC102', N'Programming Fundamentals'),
        (N'CSC100', N'Application of Information and Communication Technologies (AICT)'),
        (N'CSC101', N'Discrete Mathematics'),
        (N'MA123', N'Calculus I'),
        (N'PHY111', N'Applied Physics'),
        (N'CSC103', N'Object-Oriented Programming (OOP)'),
        (N'CSC104', N'Database Systems'),
        (N'CSC105', N'Digital Logic Design (DLD)'),
        (N'MA104', N'Calculus II'),
        (N'HU-102', N'Functional English'),
        (N'CSC200', N'Data Structures and Algorithms (DSA)'),
        (N'MA234', N'Linear Algebra'),
        (N'CSC203', N'Computer Networks'),
        (N'CSC204', N'Software Engineering'),
        (N'DS270', N'Introduction to Data Science');

    -- Update existing courses
    UPDATE existingCourse
    SET
        existingCourse.CourseName = catalog.CourseName,
        existingCourse.DepartmentId = @DsDepartmentId
    FROM dbo.Courses AS existingCourse
    INNER JOIN @Catalog AS catalog
        ON catalog.CourseCode = existingCourse.CourseCode;

    -- Insert missing courses
    INSERT INTO dbo.Courses
        (CourseCode, CourseName, DepartmentId)
    SELECT
        catalog.CourseCode,
        catalog.CourseName,
        @DsDepartmentId
    FROM @Catalog AS catalog
    WHERE NOT EXISTS
    (
        SELECT 1
        FROM dbo.Courses AS existingCourse
        WHERE existingCourse.CourseCode = catalog.CourseCode
    );

    COMMIT TRANSACTION;

END TRY
BEGIN CATCH

    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;

    THROW;

END CATCH;
GO
