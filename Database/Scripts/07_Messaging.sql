-- =========================================================================
-- 07_Day8_Messaging.sql
-- Day 8: Chat & Messaging Schema Design (SRS FR-34)
-- Target Database: CampusBazaarDb on (localdb)\MSSQLLocalDB
-- =========================================================================

USE [CampusBazaarDb];
GO

-- 1. Conversations table (supports peer chat rooms/threads and optional AI/bot flag)
IF OBJECT_ID(N'dbo.Conversations', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Conversations (
        [ConversationId] INT IDENTITY(1,1) NOT NULL,
        [ConversationType] NVARCHAR(30) NOT NULL
            CONSTRAINT [DF_Conversations_ConversationType] DEFAULT (N'Direct'),
        [Title] NVARCHAR(150) NULL,
        [CreatedByUserId] INT NULL,
        [CreatedAt] DATETIME2 NOT NULL
            CONSTRAINT [DF_Conversations_CreatedAt] DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_Conversations] PRIMARY KEY CLUSTERED ([ConversationId]),
        CONSTRAINT [FK_Conversations_CreatedByUser] FOREIGN KEY ([CreatedByUserId])
            REFERENCES dbo.Users ([UserId]),
        CONSTRAINT [CK_Conversations_ConversationType] CHECK ([ConversationType] IN (N'Direct', N'Group', N'Assistant'))
    );
END
GO

-- 2. ConversationParticipants table (links users to conversations)
IF OBJECT_ID(N'dbo.ConversationParticipants', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ConversationParticipants (
        [ConversationId] INT NOT NULL,
        [UserId] INT NOT NULL,
        [JoinedAt] DATETIME2 NOT NULL
            CONSTRAINT [DF_ConversationParticipants_JoinedAt] DEFAULT (SYSUTCDATETIME()),
        [LastReadAt] DATETIME2 NULL,
        CONSTRAINT [PK_ConversationParticipants] PRIMARY KEY CLUSTERED ([ConversationId], [UserId]),
        CONSTRAINT [FK_ConversationParticipants_Conversations] FOREIGN KEY ([ConversationId])
            REFERENCES dbo.Conversations ([ConversationId]),
        CONSTRAINT [FK_ConversationParticipants_Users] FOREIGN KEY ([UserId])
            REFERENCES dbo.Users ([UserId])
    );
END
GO

-- 3. Messages table (stores conversation ID, sender ID, text content, and timestamps)
IF OBJECT_ID(N'dbo.Messages', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Messages (
        [MessageId] INT IDENTITY(1,1) NOT NULL,
        [ConversationId] INT NOT NULL,
        [SenderId] INT NOT NULL,
        [Content] NVARCHAR(MAX) NOT NULL,
        [SentAt] DATETIME2 NOT NULL
            CONSTRAINT [DF_Messages_SentAt] DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_Messages] PRIMARY KEY CLUSTERED ([MessageId]),
        CONSTRAINT [FK_Messages_Conversations] FOREIGN KEY ([ConversationId])
            REFERENCES dbo.Conversations ([ConversationId]),
        CONSTRAINT [FK_Messages_Users] FOREIGN KEY ([SenderId])
            REFERENCES dbo.Users ([UserId])
    );
END
GO

-- 4. Indexes for fetching conversation messages chronologically and user conversations
IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_Messages_ConversationId_SentAt' AND object_id = OBJECT_ID(N'dbo.Messages')
)
BEGIN
    CREATE NONCLUSTERED INDEX [IX_Messages_ConversationId_SentAt]
        ON [dbo].[Messages] ([ConversationId], [SentAt] ASC);
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_Messages_SenderId' AND object_id = OBJECT_ID(N'dbo.Messages')
)
BEGIN
    CREATE NONCLUSTERED INDEX [IX_Messages_SenderId]
        ON [dbo].[Messages] ([SenderId]);
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_ConversationParticipants_UserId' AND object_id = OBJECT_ID(N'dbo.ConversationParticipants')
)
BEGIN
    CREATE NONCLUSTERED INDEX [IX_ConversationParticipants_UserId]
        ON [dbo].[ConversationParticipants] ([UserId]);
END
GO