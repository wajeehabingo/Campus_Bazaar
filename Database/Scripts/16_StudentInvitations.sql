/*
    Campus Bazaar - Student invitation schema
    Safe to run repeatedly. Does not delete or overwrite invitation records.

    IMPORTANT:
    - Run this against the SAME database configured in ConnectionStrings:DefaultConnection.
    - dbo.Departments and dbo.Users must already exist.
    - DepartmentId must be unique so it can be referenced by the invitation FK.
*/
USE [CampusBazaarDb];
GO
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF OBJECT_ID(N'dbo.Departments', N'U') IS NULL
    THROW 51001, 'dbo.Departments is missing. Run Database/Scripts/02_CreateTables.sql and 03_AddConstraints.sql first.', 1;
IF OBJECT_ID(N'dbo.Users', N'U') IS NULL
    THROW 51002, 'dbo.Users is missing. Run Database/Scripts/02_CreateTables.sql and 03_AddConstraints.sql first.', 1;

/* A foreign key can only reference a primary/unique key. Older setup sequences
   sometimes ran this script before the core constraints were installed. */
IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes AS i
    INNER JOIN sys.index_columns AS ic
        ON ic.object_id = i.object_id AND ic.index_id = i.index_id
    INNER JOIN sys.columns AS c
        ON c.object_id = ic.object_id AND c.column_id = ic.column_id
    WHERE i.object_id = OBJECT_ID(N'dbo.Departments')
      AND i.is_unique = 1
      AND i.is_disabled = 0
      AND ic.key_ordinal = 1
      AND c.name = N'DepartmentId'
)
BEGIN
    IF EXISTS (
        SELECT DepartmentId
        FROM dbo.Departments
        GROUP BY DepartmentId
        HAVING COUNT(*) > 1
    )
        THROW 51003, 'dbo.Departments.DepartmentId contains duplicates; repair the department table before applying invitations.', 1;

    CREATE UNIQUE INDEX UX_Departments_DepartmentId_StudentInvitations
        ON dbo.Departments(DepartmentId);
END;
GO

IF OBJECT_ID(N'dbo.StudentInvitations', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.StudentInvitations
    (
        RegistrationNumber NVARCHAR(50) NOT NULL,
        FullName NVARCHAR(150) NOT NULL,
        DepartmentId INT NOT NULL,
        InvitationCodeHash NVARCHAR(255) NOT NULL,
        ImportedAtUtc DATETIME2(7) NOT NULL
            CONSTRAINT DF_StudentInvitations_ImportedAtUtc DEFAULT (SYSUTCDATETIME()),
        ExpiresAtUtc DATETIME2(7) NOT NULL,
        RedeemedAtUtc DATETIME2(7) NULL,
        CONSTRAINT PK_StudentInvitations PRIMARY KEY CLUSTERED (RegistrationNumber),
        CONSTRAINT FK_StudentInvitations_Departments
            FOREIGN KEY (DepartmentId) REFERENCES dbo.Departments(DepartmentId)
    );
END;
GO

/* Fail clearly instead of letting the API later fail with SQL error 207.
   Existing rows are preserved; this script deliberately does not guess values
   for a legacy table with a different schema. */
DECLARE @MissingColumns NVARCHAR(1000) = N'';
IF COL_LENGTH(N'dbo.StudentInvitations', N'RegistrationNumber') IS NULL SET @MissingColumns += N'RegistrationNumber, ';
IF COL_LENGTH(N'dbo.StudentInvitations', N'FullName') IS NULL SET @MissingColumns += N'FullName, ';
IF COL_LENGTH(N'dbo.StudentInvitations', N'DepartmentId') IS NULL SET @MissingColumns += N'DepartmentId, ';
IF COL_LENGTH(N'dbo.StudentInvitations', N'InvitationCodeHash') IS NULL SET @MissingColumns += N'InvitationCodeHash, ';
IF COL_LENGTH(N'dbo.StudentInvitations', N'ImportedAtUtc') IS NULL SET @MissingColumns += N'ImportedAtUtc, ';
IF COL_LENGTH(N'dbo.StudentInvitations', N'ExpiresAtUtc') IS NULL SET @MissingColumns += N'ExpiresAtUtc, ';
IF COL_LENGTH(N'dbo.StudentInvitations', N'RedeemedAtUtc') IS NULL SET @MissingColumns += N'RedeemedAtUtc, ';

IF LEN(@MissingColumns) > 0
BEGIN
    SET @MissingColumns = LEFT(@MissingColumns, LEN(@MissingColumns) - 1);
    DECLARE @ErrorMessage NVARCHAR(2048) =
        N'dbo.StudentInvitations exists but is incompatible. Missing columns: ' + @MissingColumns +
        N'. Back up the table and inspect its schema before migrating it; this script will not delete existing invitation data.';
    THROW 51004, @ErrorMessage, 1;
END;
GO

/* Ensure the key and relationship expected by the API are present. */
IF NOT EXISTS (
    SELECT 1
    FROM sys.key_constraints AS kc
    INNER JOIN sys.index_columns AS ic
        ON ic.object_id = kc.parent_object_id AND ic.index_id = kc.unique_index_id
    INNER JOIN sys.columns AS c
        ON c.object_id = ic.object_id AND c.column_id = ic.column_id
    WHERE kc.parent_object_id = OBJECT_ID(N'dbo.StudentInvitations')
      AND kc.type = N'PK'
      AND ic.key_ordinal = 1
      AND c.name = N'RegistrationNumber'
)
    THROW 51005, 'dbo.StudentInvitations must have a primary key on RegistrationNumber. Back up and repair the table before using invitations.', 1;

IF NOT EXISTS (
    SELECT 1
    FROM sys.foreign_keys AS fk
    INNER JOIN sys.foreign_key_columns AS fkc ON fkc.constraint_object_id = fk.object_id
    WHERE fk.parent_object_id = OBJECT_ID(N'dbo.StudentInvitations')
      AND fk.referenced_object_id = OBJECT_ID(N'dbo.Departments')
      AND COL_NAME(fkc.parent_object_id, fkc.parent_column_id) = N'DepartmentId'
      AND COL_NAME(fkc.referenced_object_id, fkc.referenced_column_id) = N'DepartmentId'
)
    ALTER TABLE dbo.StudentInvitations WITH CHECK
        ADD CONSTRAINT FK_StudentInvitations_Departments
        FOREIGN KEY (DepartmentId) REFERENCES dbo.Departments(DepartmentId);
GO

PRINT 'Student invitation schema is ready.';
GO
