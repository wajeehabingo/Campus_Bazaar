-- =========================================================================
-- 10_ReportingAndAdminAudit.sql
-- Day 11: Resource Reporting & Admin Audit Tables
-- Target Database: CampusBazaarDb on (localdb)\MSSQLLocalDB
-- =========================================================================

USE [CampusBazaarDb];
GO

-- 1. Create ResourceReports table for reporting inappropriate or problematic resources
IF OBJECT_ID(N'dbo.ResourceReports', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ResourceReports (
        [ReportId] INT IDENTITY(1,1) NOT NULL,
        [ResourceId] INT NOT NULL,
        [ReporterId] INT NOT NULL,
        [Reason] NVARCHAR(500) NOT NULL,
        [Details] NVARCHAR(MAX) NULL,
        [Status] NVARCHAR(30) NOT NULL
            CONSTRAINT [DF_ResourceReports_Status] DEFAULT (N'Pending'),
        [ReviewedByAdminId] INT NULL,
        [ResolutionNotes] NVARCHAR(500) NULL,
        [CreatedAt] DATETIME2 NOT NULL
            CONSTRAINT [DF_ResourceReports_CreatedAt] DEFAULT (SYSUTCDATETIME()),
        [ResolvedAt] DATETIME2 NULL,
        CONSTRAINT [PK_ResourceReports] PRIMARY KEY CLUSTERED ([ReportId]),
        CONSTRAINT [FK_ResourceReports_Resources] FOREIGN KEY ([ResourceId])
            REFERENCES dbo.Resources ([ResourceId]),
        CONSTRAINT [FK_ResourceReports_Reporter] FOREIGN KEY ([ReporterId])
            REFERENCES dbo.Users ([UserId]),
        CONSTRAINT [FK_ResourceReports_ReviewedByAdmin] FOREIGN KEY ([ReviewedByAdminId])
            REFERENCES dbo.Users ([UserId]),
        CONSTRAINT [CK_ResourceReports_Status] CHECK ([Status] IN (N'Pending', N'UnderReview', N'Resolved', N'Dismissed'))
    );
END
GO

-- 2. Create AdminAuditLogs table to track admin actions (user suspensions, report resolutions, etc.)
IF OBJECT_ID(N'dbo.AdminAuditLogs', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AdminAuditLogs (
        [AuditId] INT IDENTITY(1,1) NOT NULL,
        [AdminUserId] INT NOT NULL,
        [TargetUserId] INT NULL,
        [TargetResourceId] INT NULL,
        [TargetReportId] INT NULL,
        [ActionType] NVARCHAR(60) NOT NULL, -- e.g., 'SuspendUser', 'ActivateUser', 'ResolveReport', 'RemoveResource'
        [ActionSummary] NVARCHAR(500) NOT NULL,
        [CreatedAt] DATETIME2 NOT NULL
            CONSTRAINT [DF_AdminAuditLogs_CreatedAt] DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_AdminAuditLogs] PRIMARY KEY CLUSTERED ([AuditId]),
        CONSTRAINT [FK_AdminAuditLogs_AdminUser] FOREIGN KEY ([AdminUserId])
            REFERENCES dbo.Users ([UserId]),
        CONSTRAINT [FK_AdminAuditLogs_TargetUser] FOREIGN KEY ([TargetUserId])
            REFERENCES dbo.Users ([UserId]),
        CONSTRAINT [FK_AdminAuditLogs_TargetResource] FOREIGN KEY ([TargetResourceId])
            REFERENCES dbo.Resources ([ResourceId]),
        CONSTRAINT [FK_AdminAuditLogs_TargetReport] FOREIGN KEY ([TargetReportId])
            REFERENCES dbo.ResourceReports ([ReportId])
    );
END
GO

-- 3. Indexes for admin queues and audit history
IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_ResourceReports_Status_CreatedAt' AND object_id = OBJECT_ID(N'dbo.ResourceReports')
)
BEGIN
    CREATE NONCLUSTERED INDEX [IX_ResourceReports_Status_CreatedAt]
        ON [dbo].[ResourceReports] ([Status], [CreatedAt] DESC)
        INCLUDE ([ResourceId], [ReporterId], [Reason]);
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_AdminAuditLogs_AdminUserId_CreatedAt' AND object_id = OBJECT_ID(N'dbo.AdminAuditLogs')
)
BEGIN
    CREATE NONCLUSTERED INDEX [IX_AdminAuditLogs_AdminUserId_CreatedAt]
        ON [dbo].[AdminAuditLogs] ([AdminUserId], [CreatedAt] DESC)
        INCLUDE ([ActionType], [TargetUserId], [TargetReportId]);
END
GO