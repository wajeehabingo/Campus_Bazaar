USE [CampusBazaarDb];
GO

IF OBJECT_ID(N'dbo.Departments', N'U') IS NULL OR OBJECT_ID(N'dbo.Courses', N'U') IS NULL
	THROW 50017, 'dbo.Departments and dbo.Courses are required before applying the student course catalog.', 1;
GO

SET XACT_ABORT ON;
BEGIN TRY
	BEGIN TRANSACTION;

	DECLARE @DataScienceDepartmentId INT;
	SELECT @DataScienceDepartmentId = DepartmentId
	FROM dbo.Departments
	WHERE DepartmentCode = N'DS';

	IF @DataScienceDepartmentId IS NULL
		THROW 50018, 'The DS department is required for this course catalog.', 1;

	DECLARE @CourseCatalog TABLE
	(
		CourseCode NVARCHAR(20) NOT NULL PRIMARY KEY,
		CourseName NVARCHAR(150) NOT NULL
	);

	INSERT INTO @CourseCatalog (CourseCode, CourseName)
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

	IF EXISTS
	(
		SELECT 1
		FROM @CourseCatalog AS catalog
		INNER JOIN dbo.Courses AS existingCourse
			ON existingCourse.CourseCode = catalog.CourseCode
		WHERE existingCourse.CourseName <> catalog.CourseName
		   OR existingCourse.DepartmentId <> @DataScienceDepartmentId
	)
		THROW 50019, 'A listed course code already exists with a different name or department. Review dbo.Courses before applying this catalog.', 1;

	INSERT INTO dbo.Courses (CourseCode, CourseName, DepartmentId)
	SELECT catalog.CourseCode, catalog.CourseName, @DataScienceDepartmentId
	FROM @CourseCatalog AS catalog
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
