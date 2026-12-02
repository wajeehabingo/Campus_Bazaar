-- =========================================================================
-- 06_Day7_ActivityTracking.sql
-- Day 7: Resource Popularity & Activity Tracking Schema
-- Target Database: CampusBazaarDb on (localdb)\MSSQLLocalDB
-- =========================================================================

USE [CampusBazaarDb];
GO

-- 1. Add ViewCount and DownloadCount columns to dbo.Resources for popularity sorting
IF COL_LENGTH(N'dbo.Resources', N'ViewCount') IS NULL
BEGIN
    ALTER TABLE dbo.Resources
    ADD [ViewCount] BIGINT NOT NULL
        CONSTRAINT [DF_Resources_ViewCount] DEFAULT (0),
        CONSTRAINT [CK_Resources_ViewCount] CHECK ([ViewCount] >= 0);
END
GO

IF COL_LENGTH(N'dbo.Resources', N'DownloadCount') IS NULL
BEGIN
    ALTER TABLE dbo.Resources
    ADD [DownloadCount] BIGINT NOT NULL
        CONSTRAINT [DF_Resources_DownloadCount] DEFAULT (0),
        CONSTRAINT [CK_Resources_DownloadCount] CHECK ([DownloadCount] >= 0);
END
GO

-- 2. Create ResourceActivities table to track individual view/download events
IF OBJECT_ID(N'dbo.ResourceActivities', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ResourceActivities (
        [ActivityId] INT IDENTITY(1,1) NOT NULL,
        [ResourceId] INT NOT NULL,
        [UserId] INT NULL,
        [ActivityType] NVARCHAR(20) NOT NULL,
        [OccurredAt] DATETIME2 NOT NULL
            CONSTRAINT [DF_ResourceActivities_OccurredAt] DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_ResourceActivities] PRIMARY KEY CLUSTERED ([ActivityId]),
        CONSTRAINT [FK_ResourceActivities_Resources] FOREIGN KEY ([ResourceId])
            REFERENCES dbo.Resources ([ResourceId]),
        CONSTRAINT [FK_ResourceActivities_Users] FOREIGN KEY ([UserId])
            REFERENCES dbo.Users ([UserId]),
        CONSTRAINT [CK_ResourceActivities_ActivityType] CHECK ([ActivityType] IN (N'View', N'Download'))
    );
END
GO

-- 3. Add indexes to speed up popularity sorting and activity history queries
IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_Resources_Popularity' AND object_id = OBJECT_ID(N'dbo.Resources')
)
BEGIN
    CREATE NONCLUSTERED INDEX [IX_Resources_Popularity]
        ON [dbo].[Resources] ([Status], [DownloadCount] DESC, [ViewCount] DESC);
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_ResourceActivities_ResourceId_OccurredAt'
      AND object_id = OBJECT_ID(N'dbo.ResourceActivities')
)
BEGIN
    CREATE NONCLUSTERED INDEX [IX_ResourceActivities_ResourceId_OccurredAt]
        ON [dbo].[ResourceActivities] ([ResourceId], [OccurredAt] DESC);
END
GO