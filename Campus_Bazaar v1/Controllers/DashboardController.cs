using System.Data;
using System.Security.Claims;
using Campus_Bazaar_v1.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace Campus_Bazaar_v1.Controllers;

[ApiController]
[Route("api/[controller]")]
[AllowAnonymous]
public class DashboardController : ControllerBase
{
    private readonly string _connectionString;

    public DashboardController(IConfiguration configuration)
    {
        _connectionString =
            configuration.GetConnectionString("DefaultConnection")
            ?? configuration.GetConnectionString("CampusBazaarDb")
            ?? "Server=(localdb)\\MSSQLLocalDB;Database=CampusBazaarDb;Trusted_Connection=True;TrustServerCertificate=True;";
    }

    [HttpGet("summary")]
    [HttpGet("/api/students/dashboard")]
    public async Task<IActionResult> GetSummary([FromQuery] int? userId = null, [FromQuery] string? department = null)
    {
        var effectiveUserId = userId ?? TryGetAuthenticatedUserId();

        var summary = new DashboardSummaryDto
        {
            UserId = effectiveUserId,
            DepartmentCode = department,
            QuizCount = 0
        };

        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();

        // Active mentors count
        const string mentorsSql = "SELECT COUNT(1) FROM dbo.Mentors WHERE IsActive = 1;";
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

        // Upload, view, and download metrics from Resources
        const string statsSql = @"
            SELECT
                COUNT(1) AS TotalUploads,
                SUM(CASE WHEN r.Status = N'Published' THEN 1 ELSE 0 END) AS PublishedUploads,
                SUM(CASE WHEN r.Status = N'Flagged' THEN 1 ELSE 0 END) AS FlaggedUploads,
                ISNULL(SUM(CAST(r.ViewCount AS BIGINT)), 0) AS TotalViews,
                ISNULL(SUM(CAST(r.DownloadCount AS BIGINT)), 0) AS TotalDownloads
            FROM dbo.Resources r
            WHERE (@UserId IS NULL OR r.UploadedByUserId = @UserId);";

        await using (var statsCmd = new SqlCommand(statsSql, conn))
        {
            statsCmd.Parameters.Add("@UserId", SqlDbType.Int).Value = (object?)effectiveUserId ?? DBNull.Value;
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

        // If a specific userId is queried, also include their logged download events from ResourceActivities
        if (effectiveUserId.HasValue)
        {
            const string activityDownloadsSql = @"
                SELECT COUNT(1)
                FROM dbo.ResourceActivities
                WHERE UserId = @UserId AND ActivityType = N'Download';";
            await using var actCmd = new SqlCommand(activityDownloadsSql, conn);
            actCmd.Parameters.Add("@UserId", SqlDbType.Int).Value = effectiveUserId.Value;
            var activityDownloads = Convert.ToInt64(await actCmd.ExecuteScalarAsync() ?? 0L);
            if (activityDownloads > summary.DownloadsCount)
            {
                summary.DownloadsCount = activityDownloads;
            }
        }

        // Recent resources list
        const string recentSql = @"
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
            WHERE (@UserId IS NULL OR r.UploadedByUserId = @UserId)
            ORDER BY r.CreatedAt DESC;";

        await using (var recentCmd = new SqlCommand(recentSql, conn))
        {
            recentCmd.Parameters.Add("@UserId", SqlDbType.Int).Value = (object?)effectiveUserId ?? DBNull.Value;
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
        var raw = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("userId");
        return int.TryParse(raw, out var parsed) ? parsed : null;
    }
}