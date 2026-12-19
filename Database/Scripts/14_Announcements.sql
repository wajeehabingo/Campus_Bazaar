cdUSE [CampusBazaarDb];
GO

IF OBJECT_ID(N'dbo.Departments', N'U') IS NULL
	THROW 50014, 'dbo.Departments is required. Run 02_CreateTables.sql and 03_AddConstraints.sql first.', 1;
IF OBJECT_ID(N'dbo.Users', N'U') IS NULL
	THROW 50015, 'dbo.Users is required. Run 02_CreateTables.sql and 03_AddConstraints.sql first.', 1;
IF NOT EXISTS (SELECT 1 FROM sys.key_constraints WHERE parent_object_id = OBJECT_ID(N'dbo.Departments') AND type = N'PK')
	THROW 50016, 'dbo.Departments requires its primary key. Run 03_AddConstraints.sql first.', 1;
IF NOT EXISTS (SELECT 1 FROM sys.key_constraints WHERE parent_object_id = OBJECT_ID(N'dbo.Users') AND type = N'PK')
	THROW 50017, 'dbo.Users requires its primary key. Run 03_AddConstraints.sql first.', 1;
GO

IF OBJECT_ID(N'dbo.Announcements', N'U') IS NOT NULL
   AND (
	   COL_LENGTH(N'dbo.Announcements', N'AnnouncementId') IS NULL
	   OR COL_LENGTH(N'dbo.Announcements', N'Title') IS NULL
	   OR COL_LENGTH(N'dbo.Announcements', N'Body') IS NULL
	   OR COL_LENGTH(N'dbo.Announcements', N'DepartmentId') IS NULL
	   OR COL_LENGTH(N'dbo.Announcements', N'PostedByUserId') IS NULL
	   OR COL_LENGTH(N'dbo.Announcements', N'CreatedAt') IS NULL
   )
	THROW 50018, 'dbo.Announcements exists but is incompatible with the API contract; inspect the existing schema before changing it.', 1;
GO

IF OBJECT_ID(N'dbo.Announcements', N'U') IS NULL
BEGIN
	CREATE TABLE dbo.Announcements (
		AnnouncementId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Announcements PRIMARY KEY,
		Title NVARCHAR(200) NOT NULL,
		Body NVARCHAR(4000) NOT NULL,
		DepartmentId INT NULL,
		PostedByUserId INT NOT NULL,
		CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_Announcements_CreatedAt DEFAULT (SYSUTCDATETIME()),
		CONSTRAINT FK_Announcements_Departments FOREIGN KEY (DepartmentId)
			REFERENCES dbo.Departments (DepartmentId),
		CONSTRAINT FK_Announcements_Users FOREIGN KEY (PostedByUserId)
			REFERENCES dbo.Users (UserId),
		CONSTRAINT CK_Announcements_Title_NotBlank CHECK (LEN(LTRIM(RTRIM(Title))) > 0),
		CONSTRAINT CK_Announcements_Body_NotBlank CHECK (LEN(LTRIM(RTRIM(Body))) > 0)
	);
END;
GO

IF NOT EXISTS (
	SELECT 1 FROM sys.indexes
	WHERE object_id = OBJECT_ID(N'dbo.Announcements')
	  AND name = N'IX_Announcements_CreatedAt'
)
BEGIN
	CREATE INDEX IX_Announcements_CreatedAt
		ON dbo.Announcements (CreatedAt DESC, AnnouncementId DESC)
		INCLUDE (DepartmentId, Title);
END;
GO
