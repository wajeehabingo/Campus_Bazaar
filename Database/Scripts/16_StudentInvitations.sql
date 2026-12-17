USE [CampusBazaarDb];
GO

IF OBJECT_ID(N'dbo.StudentInvitations', N'U') IS NULL
BEGIN
	CREATE TABLE dbo.StudentInvitations (
		RegistrationNumber NVARCHAR(50) NOT NULL,
		FullName NVARCHAR(150) NOT NULL,
		DepartmentId INT NOT NULL,
		InvitationCodeHash NVARCHAR(255) NOT NULL,
		ImportedAtUtc DATETIME2 NOT NULL,
		ExpiresAtUtc DATETIME2 NOT NULL,
		RedeemedAtUtc DATETIME2 NULL,
		CONSTRAINT PK_StudentInvitations PRIMARY KEY CLUSTERED (RegistrationNumber),
		CONSTRAINT FK_StudentInvitations_Departments FOREIGN KEY (DepartmentId)
			REFERENCES dbo.Departments (DepartmentId)
	);
END;
GO
