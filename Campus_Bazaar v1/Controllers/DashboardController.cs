using System.Data;
using System.Security.Claims;
using Campus_Bazaar_v1.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace Campus_Bazaar_v1.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class DashboardController : ControllerBase
{
    private readonly string _connectionString;

    public DashboardController(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? configuration.GetConnectionString("CampusBazaarDb")
            ?? throw new InvalidOperationException("Database connection string is not configured.");
    }

    [HttpGet("summary")]
    [HttpGet("/api/students/dashboard")]
    public async Task<IActionResult> GetSummary([FromQuery] string? department = null)
    {
        var effectiveUserId = TryGetAuthenticatedUserId();
        if (!effectiveUserId.HasValue)
        {
            return Unauthorized();
        }

        var userId = effectiveUserId.Value;
        var summary = new DashboardSummaryDto
        {
            UserId = userId,
            DepartmentCode = department
        };

        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();

        // Active mentors count (guard optional Mentors table)
        const string mentorsSql = @"
            IF OBJECT_ID(N'dbo.Mentors', N'U') IS NOT NULL
                SELECT COUNT(1) FROM dbo.Mentors WHERE IsActive = 1;
            ELSE
                SELECT 0;";
        await using (var mentorCmd = new SqlCommand(mentorsSql, conn))
        {
            summary.ActiveMentorsCount = Convert.ToInt32(await mentorCmd.ExecuteScalarAsync() ?? 0);
        }

        // Department resources count (if department specified, filter by it; otherwise all published resources)
        const string deptResSql = @"
            SELECT COUNT(1)
            FROM dbo.Resources r
            INNER JOIN dbo.Courses c ON r.CourseId = c.CourseId
            INNER JOIN dbo.Departments d ON c.DepartmentId = d.DepartmentId
            WHERE r.Status = N'Published'
              AND (
                  @Department IS NULL
                  OR LTRIM(RTRIM(@Department)) = N''
                  OR UPPER(LTRIM(RTRIM(@Department))) = N'ALL'
                  OR UPPER(d.DepartmentCode) = UPPER(LTRIM(RTRIM(@Department)))
              );";
        await using (var deptCmd = new SqlCommand(deptResSql, conn))
        {
            deptCmd.Parameters.Add("@Department", SqlDbType.NVarChar, 20).Value = (object?)department ?? DBNull.Value;
            summary.DepartmentResourcesCount = Convert.ToInt32(await deptCmd.ExecuteScalarAsync() ?? 0);
        }

        var hasActivityColumns = false;
        const string activityColsSql = @"
            SELECT CASE
                WHEN COL_LENGTH(N'dbo.Resources', N'ViewCount') IS NOT NULL
                 AND COL_LENGTH(N'dbo.Resources', N'DownloadCount') IS NOT NULL
                THEN 1 ELSE 0 END;";
        await using (var colsCmd = new SqlCommand(activityColsSql, conn))
        {
            hasActivityColumns = Convert.ToInt32(await colsCmd.ExecuteScalarAsync() ?? 0) == 1;
        }

        var statsSql = hasActivityColumns
            ? @"
            SELECT
                COUNT(1) AS TotalUploads,
                SUM(CASE WHEN r.Status = N'Published' THEN 1 ELSE 0 END) AS PublishedUploads,
                SUM(CASE WHEN r.Status = N'Flagged' THEN 1 ELSE 0 END) AS FlaggedUploads,
                ISNULL(SUM(CAST(r.ViewCount AS BIGINT)), 0) AS TotalViews,
                ISNULL(SUM(CAST(r.DownloadCount AS BIGINT)), 0) AS TotalDownloads
            FROM dbo.Resources r
            WHERE r.UploadedByUserId = @UserId;"
            : @"
            SELECT
                COUNT(1) AS TotalUploads,
                SUM(CASE WHEN r.Status = N'Published' THEN 1 ELSE 0 END) AS PublishedUploads,
                SUM(CASE WHEN r.Status = N'Flagged' THEN 1 ELSE 0 END) AS FlaggedUploads,
                CAST(0 AS BIGINT) AS TotalViews,
                CAST(0 AS BIGINT) AS TotalDownloads
            FROM dbo.Resources r
            WHERE r.UploadedByUserId = @UserId;";

        await using (var statsCmd = new SqlCommand(statsSql, conn))
        {
            statsCmd.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
            await using var reader = await statsCmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                summary.UploadsCount = reader.IsDBNull(0) ? 0 : reader.GetInt32(0);
                summary.PublishedUploadsCount = reader.IsDBNull(1) ? 0 : reader.GetInt32(1);
                summary.FlaggedUploadsCount = reader.IsDBNull(2) ? 0 : reader.GetInt32(2);
                summary.ViewsCount = reader.IsDBNull(3) ? 0L : reader.GetInt64(3);
                summary.DownloadsCount = reader.IsDBNull(4) ? 0L : reader.GetInt64(4);
            }
        }

        // Recent resources list
        var recentSql = hasActivityColumns
            ? @"
            SELECT TOP 5
                r.ResourceId,
                r.Title,
                r.FileType,
                r.FileSize,
                r.Status,
                c.CourseCode,
                d.DepartmentCode,
                r.ViewCount,
                r.DownloadCount,
                r.CreatedAt
            FROM dbo.Resources r
            INNER JOIN dbo.Courses c ON r.CourseId = c.CourseId
            INNER JOIN dbo.Departments d ON c.DepartmentId = d.DepartmentId
            WHERE r.UploadedByUserId = @UserId
            ORDER BY r.CreatedAt DESC;"
            : @"
            SELECT TOP 5
                r.ResourceId,
                r.Title,
                r.FileType,
                r.FileSize,
                r.Status,
                c.CourseCode,
                d.DepartmentCode,
                CAST(0 AS BIGINT) AS ViewCount,
                CAST(0 AS BIGINT) AS DownloadCount,
                r.CreatedAt
            FROM dbo.Resources r
            INNER JOIN dbo.Courses c ON r.CourseId = c.CourseId
            INNER JOIN dbo.Departments d ON c.DepartmentId = d.DepartmentId
            WHERE r.UploadedByUserId = @UserId
            ORDER BY r.CreatedAt DESC;";

        await using (var recentCmd = new SqlCommand(recentSql, conn))
        {
            recentCmd.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
            await using var rReader = await recentCmd.ExecuteReaderAsync();
            while (await rReader.ReadAsync())
            {
                summary.RecentResources.Add(new RecentResourceSummaryDto
                {
                    ResourceId = rReader.GetInt32(0),
                    Title = rReader.GetString(1),
                    FileType = rReader.GetString(2),
                    FileSize = rReader.GetInt64(3),
                    Status = rReader.GetString(4),
                    CourseCode = rReader.GetString(5),
                    DepartmentCode = rReader.GetString(6),
                    ViewCount = rReader.GetInt64(7),
                    DownloadCount = rReader.GetInt64(8),
                    CreatedAt = rReader.GetDateTime(9)
                });
            }
        }

        return Ok(summary);
    }

    private int? TryGetAuthenticatedUserId()
    {
        var raw = User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("nameid")
            ?? User.FindFirstValue("sub")
            ?? User.FindFirstValue("userId");
        return int.TryParse(raw, out var parsed) ? parsed : null;
    }
}
