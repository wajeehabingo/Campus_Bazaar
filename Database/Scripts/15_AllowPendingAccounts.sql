USE [CampusBazaarDb];
GO

IF OBJECT_ID(N'dbo.Users', N'U') IS NULL
	THROW 50015, 'dbo.Users does not exist. Apply the base database scripts first.', 1;
GO

SET XACT_ABORT ON;
BEGIN TRY
	BEGIN TRANSACTION;

	IF EXISTS (
		SELECT 1
		FROM sys.default_constraints
		WHERE parent_object_id = OBJECT_ID(N'dbo.Users')
		  AND name = N'DF_Users_AccountStatus'
	)
		ALTER TABLE dbo.Users DROP CONSTRAINT DF_Users_AccountStatus;

	ALTER TABLE dbo.Users
	ADD CONSTRAINT DF_Users_AccountStatus DEFAULT (N'Pending') FOR AccountStatus;

	IF EXISTS (
		SELECT 1
		FROM sys.check_constraints
		WHERE parent_object_id = OBJECT_ID(N'dbo.Users')
		  AND name = N'CK_Users_AccountStatus'
	)
		ALTER TABLE dbo.Users DROP CONSTRAINT CK_Users_AccountStatus;

	ALTER TABLE dbo.Users WITH CHECK
	ADD CONSTRAINT CK_Users_AccountStatus
	CHECK (AccountStatus IN (N'Pending', N'Active', N'Suspended'));

	COMMIT TRANSACTION;
END TRY
BEGIN CATCH
	IF @@TRANCOUNT > 0
		ROLLBACK TRANSACTION;
	THROW;
END CATCH;
GO
