-- =========================================================================
-- 08_Day9_Moderation.sql
-- Day 9: Content Moderation Audit Schema (SRS FR-36)
-- Target Database: CampusBazaarDb on (localdb)\MSSQLLocalDB
-- =========================================================================

USE [CampusBazaarDb];
GO

-- 1. Add Moderation status columns to dbo.Messages table
IF COL_LENGTH(N'dbo.Messages', N'IsFlagged') IS NULL
BEGIN
    ALTER TABLE dbo.Messages
    ADD [IsFlagged] BIT NOT NULL
        CONSTRAINT [DF_Messages_IsFlagged] DEFAULT (0);
END
GO

IF COL_LENGTH(N'dbo.Messages', N'FlagReason') IS NULL
BEGIN
    ALTER TABLE dbo.Messages
    ADD [FlagReason] NVARCHAR(250) NULL;
END
GO

IF COL_LENGTH(N'dbo.Messages', N'ModerationStatus') IS NULL
BEGIN
    ALTER TABLE dbo.Messages
    ADD [ModerationStatus] NVARCHAR(30) NOT NULL
        CONSTRAINT [DF_Messages_ModerationStatus] DEFAULT (N'Clean')
        CONSTRAINT [CK_Messages_ModerationStatus] CHECK ([ModerationStatus] IN (N'Clean', N'Flagged', N'UnderReview', N'Blocked'));
END
GO

-- 2. Create ModerationLogs table to store ML classification outcomes and audit records
IF OBJECT_ID(N'dbo.ModerationLogs', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ModerationLogs (
        [LogId] INT IDENTITY(1,1) NOT NULL,
        [MessageId] INT NULL,
        [UserId] INT NOT NULL,
        [ClassificationLabel] NVARCHAR(50) NOT NULL, -- e.g., 'Spam', 'HateSpeech', 'Toxic', 'Clean'
        [ConfidenceScore] FLOAT NOT NULL,            -- ML confidence score between 0.0 and 1.0
        [ActionTaken] NVARCHAR(50) NOT NULL,          -- e.g., 'WarningSent', 'MessageBlocked', 'FlaggedForAdmin'
        [LogDetails] NVARCHAR(MAX) NULL,
        [CreatedAt] DATETIME2 NOT NULL
            CONSTRAINT [DF_ModerationLogs_CreatedAt] DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_ModerationLogs] PRIMARY KEY CLUSTERED ([LogId]),
        CONSTRAINT [FK_ModerationLogs_Messages] FOREIGN KEY ([MessageId])
            REFERENCES dbo.Messages ([MessageId]),
        CONSTRAINT [FK_ModerationLogs_Users] FOREIGN KEY ([UserId])
            REFERENCES dbo.Users ([UserId]),
        CONSTRAINT [CK_ModerationLogs_ConfidenceScore] CHECK ([ConfidenceScore] >= 0.0 AND [ConfidenceScore] <= 1.0)
    );
END
GO

-- 3. Indexes for fast retrieval of flagged messages and user moderation history
IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_Messages_IsFlagged' AND object_id = OBJECT_ID(N'dbo.Messages')
)
BEGIN
    CREATE NONCLUSTERED INDEX [IX_Messages_IsFlagged]
        ON [dbo].[Messages] ([IsFlagged])
        INCLUDE ([SenderId], [ModerationStatus], [SentAt]);
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_ModerationLogs_UserId_CreatedAt' AND object_id = OBJECT_ID(N'dbo.ModerationLogs')
)
BEGIN
    CREATE NONCLUSTERED INDEX [IX_ModerationLogs_UserId_CreatedAt]
        ON [dbo].[ModerationLogs] ([UserId], [CreatedAt] DESC);
END
GO