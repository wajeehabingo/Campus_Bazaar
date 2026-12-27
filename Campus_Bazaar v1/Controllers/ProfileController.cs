using System.Data;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace Campus_Bazaar_v1.Controllers;

[ApiController]
[Route("api/profile")]
[Authorize]
public sealed class ProfileController : ControllerBase
{
    private readonly string _connectionString;

    public ProfileController(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? configuration.GetConnectionString("CampusBazaarDb")
            ?? throw new InvalidOperationException("Database connection string is not configured.");
    }

    [HttpGet("analytics")]
    public async Task<IActionResult> GetAnalytics(CancellationToken cancellationToken)
    {
        var rawUserId = User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("userId")
            ?? User.FindFirstValue("sub");
        if (!int.TryParse(rawUserId, out var userId) || userId <= 0)
        {
            return Unauthorized(new { success = false, message = "A valid student login is required." });
        }

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using (var schemaCheck = new SqlCommand(
            "SELECT CASE WHEN OBJECT_ID(N'dbo.ResourceActivities', N'U') IS NULL THEN 0 ELSE 1 END;",
            connection))
        {
            var activityTableExists = Convert.ToInt32(await schemaCheck.ExecuteScalarAsync(cancellationToken)) == 1;
            if (!activityTableExists)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new
                {
                    success = false,
                    message = "Profile activity tracking is not installed. Apply Database/Scripts/06_ActivityTracking.sql."
                });
            }
        }

        var uploads = new List<object>();
        const string uploadsSql = @"
            SELECT r.Title, c.CourseCode, d.DepartmentCode, r.FileType, r.FileSize, r.CreatedAt, r.Status
            FROM dbo.Resources r
            INNER JOIN dbo.Courses c ON c.CourseId = r.CourseId
            INNER JOIN dbo.Departments d ON d.DepartmentId = c.DepartmentId
            WHERE r.UploadedByUserId = @UserId
            ORDER BY r.CreatedAt DESC, r.ResourceId DESC;";
        await using (var command = new SqlCommand(uploadsSql, connection))
        {
            command.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                uploads.Add(new
                {
                    title = reader.GetString(0),
                    courseCode = reader.GetString(1),
                    department = reader.GetString(2),
                    fileType = reader.GetString(3),
                    sizeKb = Math.Ceiling(reader.GetInt64(4) / 1024d),
                    date = reader.GetDateTime(5).ToString("yyyy-MM-dd"),
                    status = reader.GetString(6)
                });
            }
        }

        var downloads = new List<object>();
        const string downloadsSql = @"
            SELECT r.Title, c.CourseCode, r.Description, r.FileType, a.OccurredAt
            FROM dbo.ResourceActivities a
            INNER JOIN dbo.Resources r ON r.ResourceId = a.ResourceId
            INNER JOIN dbo.Courses c ON c.CourseId = r.CourseId
            WHERE a.UserId = @UserId AND a.ActivityType = N'Download'
            ORDER BY a.OccurredAt DESC, a.ActivityId DESC;";
        await using (var command = new SqlCommand(downloadsSql, connection))
        {
            command.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                downloads.Add(new
                {
                    title = reader.GetString(0),
                    courseCode = reader.GetString(1),
                    category = ExtractCategory(reader.IsDBNull(2) ? null : reader.GetString(2)),
                    fileType = reader.GetString(3),
                    date = reader.GetDateTime(4).ToString("yyyy-MM-dd")
                });
            }
        }

        return Ok(new
        {
            success = true,
            uploads,
            downloads,
            quizLabels = Array.Empty<string>(),
            quizScores = Array.Empty<int>(),
            categoryMix = Array.Empty<object>()
        });
    }

    private static string ExtractCategory(string? description)
    {
        const string marker = "Category:";
        var start = description?.IndexOf(marker, StringComparison.OrdinalIgnoreCase) ?? -1;
        if (start < 0)
        {
            return string.Empty;
        }

        start += marker.Length;
        var end = description!.IndexOf(" | ", start, StringComparison.Ordinal);
        return (end < 0 ? description[start..] : description[start..end]).Trim();
    }
}
