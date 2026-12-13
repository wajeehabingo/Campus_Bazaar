-- =========================================================================
-- Day 13: Execution Plan Analysis & Index / Statistics Check
-- Target Database: CampusBazaarDb on (localdb)\MSSQLLocalDB
-- =========================================================================

USE [CampusBazaarDb];
GO

SET STATISTICS IO ON;
SET STATISTICS TIME ON;

-- 1. Check current indexes across key tables
SELECT
    OBJECT_NAME(i.object_id) AS [TableName],
    i.name AS [IndexName],
    i.type_desc AS [IndexType],
    i.is_unique AS [IsUnique]
FROM sys.indexes AS i
WHERE OBJECT_NAME(i.object_id) IN (
    N'Departments', N'Courses', N'Users', N'Resources',
    N'ResourceActivities', N'Conversations', N'Messages',
    N'ModerationLogs', N'Mentors', N'ResourceReports', N'AdminAuditLogs'
)
  AND i.name IS NOT NULL
ORDER BY [TableName], [IndexName];

-- 2. Test resource search & filtering query plan
SELECT TOP 50
    r.[ResourceId],
    r.[Title],
    c.[CourseCode],
    d.[DepartmentCode],
    r.[CreatedAt]
FROM dbo.Resources AS r
INNER JOIN dbo.Courses AS c ON r.[CourseId] = c.[CourseId]
INNER JOIN dbo.Departments AS d ON c.[DepartmentId] = d.[DepartmentId]
WHERE d.[DepartmentCode] IN (N'DS', N'SE', N'BDA', N'ACP')
ORDER BY r.[CreatedAt] DESC;

-- 3. Test pending resource reports queue query plan
SELECT
    rr.[ReportId],
    rr.[ResourceId],
    rr.[ReporterId],
    rr.[Reason],
    rr.[Status],
    rr.[CreatedAt]
FROM dbo.ResourceReports AS rr
WHERE rr.[Status] = N'Pending'
ORDER BY rr.[CreatedAt] DESC;

SET STATISTICS IO OFF;
SET STATISTICS TIME OFF;
GO