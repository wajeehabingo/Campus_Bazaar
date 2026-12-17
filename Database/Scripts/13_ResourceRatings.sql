-- Resource ratings and reviews. Safe to run repeatedly.
USE [CampusBazaarDb];
GO

IF OBJECT_ID(N'dbo.ResourceRatings', N'U') IS NULL
BEGIN
	CREATE TABLE dbo.ResourceRatings
	(
		RatingId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ResourceRatings PRIMARY KEY,
		ResourceId INT NOT NULL,
		UserId INT NOT NULL,
		ReviewerName NVARCHAR(120) NOT NULL,
		Rating INT NOT NULL,
		Comment NVARCHAR(1000) NOT NULL,
		CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_ResourceRatings_CreatedAt DEFAULT (SYSUTCDATETIME()),
		CONSTRAINT FK_ResourceRatings_Resources FOREIGN KEY (ResourceId) REFERENCES dbo.Resources(ResourceId),
		CONSTRAINT FK_ResourceRatings_Users FOREIGN KEY (UserId) REFERENCES dbo.Users(UserId),
		CONSTRAINT CK_ResourceRatings_Rating CHECK (Rating BETWEEN 1 AND 5),
		CONSTRAINT UQ_ResourceRatings_ResourceId_UserId UNIQUE (ResourceId, UserId)
	);
END;
GO
