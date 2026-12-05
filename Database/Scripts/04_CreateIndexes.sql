USE [CampusBazaarDb];
GO

-- Users indexes
DROP INDEX IF EXISTS [IX_Users_DepartmentId] ON [dbo].[Users];
CREATE NONCLUSTERED INDEX [IX_Users_DepartmentId]
    ON [dbo].[Users] ([DepartmentId]);

DROP INDEX IF EXISTS [IX_Users_RegistrationNumber] ON [dbo].[Users];
CREATE NONCLUSTERED INDEX [IX_Users_RegistrationNumber]
    ON [dbo].[Users] ([RegistrationNumber]);
GO

-- Courses indexes
DROP INDEX IF EXISTS [IX_Courses_DepartmentId] ON [dbo].[Courses];
CREATE NONCLUSTERED INDEX [IX_Courses_DepartmentId]
    ON [dbo].[Courses] ([DepartmentId]);
GO

-- Resources indexes
DROP INDEX IF EXISTS [IX_Resources_CourseId] ON [dbo].[Resources];
CREATE NONCLUSTERED INDEX [IX_Resources_CourseId]
    ON [dbo].[Resources] ([CourseId]);

DROP INDEX IF EXISTS [IX_Resources_UploadedByUserId] ON [dbo].[Resources];
CREATE NONCLUSTERED INDEX [IX_Resources_UploadedByUserId]
    ON [dbo].[Resources] ([UploadedByUserId]);

DROP INDEX IF EXISTS [IX_Resources_FileHash] ON [dbo].[Resources];
CREATE NONCLUSTERED INDEX [IX_Resources_FileHash]
    ON [dbo].[Resources] ([FileHash]);

DROP INDEX IF EXISTS [IX_Resources_Title] ON [dbo].[Resources];
CREATE NONCLUSTERED INDEX [IX_Resources_Title]
    ON [dbo].[Resources] ([Title]);

DROP INDEX IF EXISTS [IX_Resources_Status_CreatedAt] ON [dbo].[Resources];
CREATE NONCLUSTERED INDEX [IX_Resources_Status_CreatedAt]
    ON [dbo].[Resources] ([Status], [CreatedAt] DESC);
GO
