USE [CampusBazaarDb];
GO

IF OBJECT_ID(N'dbo.ChatMessages', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ChatMessages (
        MessageId INT IDENTITY(1,1) NOT NULL,
        SenderRegNo VARCHAR(20) NOT NULL,
        SenderName NVARCHAR(100) NOT NULL,
        Department VARCHAR(10) NOT NULL,
        MessageText NVARCHAR(1000) NOT NULL,
        SentAt DATETIME2 NOT NULL
            CONSTRAINT DF_ChatMessages_SentAt DEFAULT (GETDATE()),
        ExpiresAt DATETIME2 NOT NULL
            CONSTRAINT DF_ChatMessages_ExpiresAt DEFAULT (DATEADD(HOUR, 24, GETDATE())),
        CONSTRAINT PK_ChatMessages PRIMARY KEY CLUSTERED (MessageId)
    );
END
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IX_ChatMessages_ExpiresAt_SentAt'
      AND object_id = OBJECT_ID(N'dbo.ChatMessages')
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_ChatMessages_ExpiresAt_SentAt
        ON dbo.ChatMessages (ExpiresAt ASC, SentAt ASC);
END
GO