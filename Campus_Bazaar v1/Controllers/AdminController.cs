using Campus_Bazaar_v1.Services;
using System.Data;
using System.Security.Claims;
using Campus_Bazaar_v1.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace Campus_Bazaar_v1.Controllers;

[ApiController]
[AllowAnonymous]
public class AdminController : ControllerBase
{
    private readonly string _connectionString;

    public AdminController(IConfiguration configuration)
    {
        _connectionString =
            configuration.GetConnectionString("DefaultConnection")
            ?? configuration.GetConnectionString("CampusBazaarDb")
            ?? "Server=(localdb)\\MSSQLLocalDB;Database=CampusBazaarDb;Trusted_Connection=True;TrustServerCertificate=True;";
    }

    [HttpPost("api/resources/{id:int}/report")]
    public async Task<IActionResult> ReportResource(int id, [FromBody] ReportResourceRequestDto request)
    {
        if (string.IsNullOrWhiteSpace(request.Reason))
        {
            return BadRequest(new
            {
                success = false,
                message = "Report reason is required.",
                data = (object?)null,
                errors = new[] { "Provide a non-empty reason." }
            });
        }

        var reporterId = ResolveUserId(request.ReporterId) ?? 1;

        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();

        const string existsSql = "SELECT COUNT(1) FROM dbo.Resources WHERE ResourceId = @Id;";
        await using (var chk = new SqlCommand(existsSql, conn))
        {
            chk.Parameters.Add("@Id", SqlDbType.Int).Value = id;
            var exists = Convert.ToInt32(await chk.ExecuteScalarAsync() ?? 0) > 0;
            if (!exists)
            {
                return NotFound(new
                {
                    success = false,
                    message = $"Resource {id} was not found.",
                    data = (object?)null,
                    errors = new[] { "Resource does not exist." }
                });
            }
        }

        int? reportId = null;
        var persistedToDb = false;

        try
        {
            const string insertSql = @"
                IF OBJECT_ID(N'dbo.ResourceReports', N'U') IS NOT NULL
                BEGIN
                    INSERT INTO dbo.ResourceReports ([ResourceId], [ReporterId], [Reason], [Status])
                    OUTPUT INSERTED.ReportId
                    VALUES (@ResourceId, @ReporterId, @Reason, N'Open');
                END;";

            await using var cmd = new SqlCommand(insertSql, conn);
            cmd.Parameters.Add("@ResourceId", SqlDbType.Int).Value = id;
            cmd.Parameters.Add("@ReporterId", SqlDbType.Int).Value = reporterId;
            cmd.Parameters.Add("@Reason", SqlDbType.NVarChar, 500).Value =
                string.IsNullOrWhiteSpace(request.Details)
                    ? request.Reason.Trim()
                    : $"{request.Reason.Trim()}: {request.Details.Trim()}";

            var scalar = await cmd.ExecuteScalarAsync();
            if (scalar != null && scalar != DBNull.Value)
            {
                reportId = Convert.ToInt32(scalar);
                persistedToDb = true;
            }
        }
        catch (SqlException)
        {
            // Keep endpoint functional if ResourceReports table isn't created yet
        }

        return StatusCode(StatusCodes.Status201Created, new
        {
            success = true,
            message = "Resource report submitted successfully.",
            data = new
            {
                reportId,
                resourceId = id,
                reporterId,
                reason = request.Reason.Trim(),
                status = "Open",
                persistedToDb
            },
            errors = Array.Empty<string>()
        });
    }

    [HttpGet("api/admin/users")]
    public async Task<IActionResult> GetUsers()
    {
        if (!IsAdminRequest())
            return ForbidAdmin();

        var users = new List<object>();

        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();

        const string sql = @"
            SELECT
                u.UserId,
                u.FullName,
                u.RegistrationNumber,
                u.Email,
                u.Role,
                u.AccountStatus,
                u.CreatedAt,
                d.DepartmentCode,
                d.DepartmentName
            FROM dbo.Users u
            LEFT JOIN dbo.Departments d ON u.DepartmentId = d.DepartmentId
            ORDER BY u.UserId DESC;";

        await using var cmd = new SqlCommand(sql, conn);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            users.Add(new
            {
                userId = r.GetInt32(0),
                fullName = r.GetString(1),
                registrationNumber = r.GetString(2),
                email = r.GetString(3),
                role = r.GetString(4),
                accountStatus = r.GetString(5),
                createdAt = r.GetDateTime(6),
                departmentCode = r.IsDBNull(7) ? null : DepartmentCodeHelper.NormalizeCode(r.GetString(7)),
                departmentName = r.IsDBNull(8) ? null : r.GetString(8)
            });
        }

        return Ok(new
        {
            success = true,
            message = "Users retrieved successfully.",
            data = users,
            errors = Array.Empty<string>()
        });
    }

    [HttpPatch("api/admin/users/{id:int}/status")]
    public async Task<IActionResult> UpdateUserStatus(int id, [FromBody] UpdateUserStatusDto request)
    {
        if (!IsAdminRequest())
            return ForbidAdmin();

        var normalizedStatus = string.Equals(request.AccountStatus, "Suspended", StringComparison.OrdinalIgnoreCase)
            ? "Suspended"
            : string.Equals(request.AccountStatus, "Active", StringComparison.OrdinalIgnoreCase)
                ? "Active"
                : null;

        if (normalizedStatus == null)
        {
            return BadRequest(new
            {
                success = false,
                message = "Invalid account status.",
                data = (object?)null,
                errors = new[] { "AccountStatus must be 'Active' or 'Suspended'." }
            });
        }

        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();

        const string sql = @"
            UPDATE dbo.Users
            SET AccountStatus = @Status
            WHERE UserId = @UserId;
            SELECT @@ROWCOUNT;";

        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.Add("@Status", SqlDbType.NVarChar, 30).Value = normalizedStatus;
        cmd.Parameters.Add("@UserId", SqlDbType.Int).Value = id;

        var rows = Convert.ToInt32(await cmd.ExecuteScalarAsync() ?? 0);
        if (rows == 0)
        {
            return NotFound(new
            {
                success = false,
                message = $"User {id} was not found.",
                data = (object?)null,
                errors = new[] { "User does not exist." }
            });
        }

        return Ok(new
        {
            success = true,
            message = $"User {id} status updated to {normalizedStatus}.",
            data = new { userId = id, accountStatus = normalizedStatus },
            errors = Array.Empty<string>()
        });
    }

    [HttpGet("api/admin/reports")]
    public async Task<IActionResult> GetReports()
    {
        if (!IsAdminRequest())
            return ForbidAdmin();

        var reports = new List<object>();

        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();

        const string existsSql = "SELECT OBJECT_ID(N'dbo.ResourceReports', N'U');";
        await using var chk = new SqlCommand(existsSql, conn);
        var obj = await chk.ExecuteScalarAsync();

        if (obj != null && obj != DBNull.Value)
        {
            const string sql = @"
                SELECT TOP 100
                    rr.ReportId,
                    rr.ResourceId,
                    r.Title AS ResourceTitle,
                    rr.ReporterId,
                    u.FullName AS ReporterName,
                    rr.Reason,
                    rr.Status,
                    rr.CreatedAt
                FROM dbo.ResourceReports rr
                LEFT JOIN dbo.Resources r ON rr.ResourceId = r.ResourceId
                LEFT JOIN dbo.Users u ON rr.ReporterId = u.UserId
                ORDER BY rr.CreatedAt DESC;";

            await using var cmd = new SqlCommand(sql, conn);
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                reports.Add(new
                {
                    reportId = reader.GetInt32(0),
                    resourceId = reader.GetInt32(1),
                    resourceTitle = reader.IsDBNull(2) ? null : reader.GetString(2),
                    reporterId = reader.GetInt32(3),
                    reporterName = reader.IsDBNull(4) ? null : reader.GetString(4),
                    reason = reader.GetString(5),
                    status = reader.GetString(6),
                    createdAt = reader.GetDateTime(7)
                });
            }
        }

        return Ok(new
        {
            success = true,
            message = "Reports retrieved successfully.",
            data = reports,
            errors = Array.Empty<string>()
        });
    }

    [HttpPatch("api/admin/reports/{id:int}/resolve")]
    public async Task<IActionResult> ResolveReport(int id, [FromBody] ResolveReportDto request)
    {
        if (!IsAdminRequest())
            return ForbidAdmin();

        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();

        const string existsSql = "SELECT OBJECT_ID(N'dbo.ResourceReports', N'U');";
        await using var chk = new SqlCommand(existsSql, conn);
        var obj = await chk.ExecuteScalarAsync();
        if (obj == null || obj == DBNull.Value)
        {
            return NotFound(new
            {
                success = false,
                message = "ResourceReports table is not present in database yet.",
                data = (object?)null,
                errors = new[] { "Apply ResourceReports SQL script first." }
            });
        }

        int? resourceId = null;
        const string getSql = "SELECT ResourceId FROM dbo.ResourceReports WHERE ReportId = @ReportId;";
        await using (var gCmd = new SqlCommand(getSql, conn))
        {
            gCmd.Parameters.Add("@ReportId", SqlDbType.Int).Value = id;
            var resObj = await gCmd.ExecuteScalarAsync();
            if (resObj == null || resObj == DBNull.Value)
            {
                return NotFound(new
                {
                    success = false,
                    message = $"Report {id} was not found.",
                    data = (object?)null,
                    errors = new[] { "Report does not exist." }
                });
            }
            resourceId = Convert.ToInt32(resObj);
        }

        var statusValue = string.IsNullOrWhiteSpace(request.Resolution) ? "Resolved" : request.Resolution.Trim();

        const string updSql = @"
            UPDATE dbo.ResourceReports
            SET Status = @Status
            WHERE ReportId = @ReportId;";
        await using (var uCmd = new SqlCommand(updSql, conn))
        {
            uCmd.Parameters.Add("@Status", SqlDbType.NVarChar, 30).Value = statusValue;
            uCmd.Parameters.Add("@ReportId", SqlDbType.Int).Value = id;
            await uCmd.ExecuteNonQueryAsync();
        }

        if (request.RemoveResource && resourceId.HasValue)
        {
            const string flagResSql = @"
                UPDATE dbo.Resources
                SET Status = N'Flagged'
                WHERE ResourceId = @ResourceId;";
            await using var rCmd = new SqlCommand(flagResSql, conn);
            rCmd.Parameters.Add("@ResourceId", SqlDbType.Int).Value = resourceId.Value;
            await rCmd.ExecuteNonQueryAsync();
        }

        return Ok(new
        {
            success = true,
            message = $"Report {id} updated to {statusValue}.",
            data = new { reportId = id, status = statusValue, resourceId, resourceFlagged = request.RemoveResource },
            errors = Array.Empty<string>()
        });
    }

    [HttpGet("api/admin/moderation-logs")]
    public async Task<IActionResult> GetModerationLogs()
    {
        if (!IsAdminRequest())
            return ForbidAdmin();

        var logs = new List<object>();

        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();

        const string existsSql = "SELECT OBJECT_ID(N'dbo.ModerationLogs', N'U');";
        await using var chk = new SqlCommand(existsSql, conn);
        var obj = await chk.ExecuteScalarAsync();

        if (obj != null && obj != DBNull.Value)
        {
            const string sql = @"
                SELECT TOP 100
                    ml.LogId,
                    ml.MessageId,
                    ml.UserId,
                    u.FullName AS UserName,
                    ml.ClassificationLabel,
                    ml.ConfidenceScore,
                    ml.ActionTaken,
                    ml.LogDetails,
                    ml.CreatedAt
                FROM dbo.ModerationLogs ml
                LEFT JOIN dbo.Users u ON ml.UserId = u.UserId
                ORDER BY ml.CreatedAt DESC;";

            await using var cmd = new SqlCommand(sql, conn);
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                logs.Add(new
                {
                    logId = reader.GetInt32(0),
                    messageId = reader.IsDBNull(1) ? (int?)null : reader.GetInt32(1),
                    userId = reader.GetInt32(2),
                    userName = reader.IsDBNull(3) ? null : reader.GetString(3),
                    classificationLabel = reader.GetString(4),
                    confidenceScore = reader.GetDouble(5),
                    actionTaken = reader.GetString(6),
                    logDetails = reader.IsDBNull(7) ? null : reader.GetString(7),
                    createdAt = reader.GetDateTime(8)
                });
            }
        }

        return Ok(new
        {
            success = true,
            message = "Moderation logs retrieved successfully.",
            data = logs,
            errors = Array.Empty<string>()
        });
    }

    private bool IsAdminRequest()
    {
        var roleClaim = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role");
        if (string.Equals(roleClaim, "Admin", StringComparison.OrdinalIgnoreCase))
            return true;

        if (Request.Headers.TryGetValue("X-User-Role", out var roleHeader) &&
            string.Equals(roleHeader.FirstOrDefault(), "Admin", StringComparison.OrdinalIgnoreCase))
            return true;

        // Allow local requests without auth header in Development mode for smooth testing
        var env = HttpContext.RequestServices.GetService<IHostEnvironment>();
        return env?.IsDevelopment() == true && !User.Identity?.IsAuthenticated == true && !Request.Headers.ContainsKey("X-User-Role");
    }

    private IActionResult ForbidAdmin() =>
        StatusCode(StatusCodes.Status403Forbidden, new
        {
            success = false,
            message = "Admin role required.",
            data = (object?)null,
            errors = new[] { "Only users with Admin role can access this endpoint." }
        });

    private int? ResolveUserId(int? explicitId)
    {
        var claimVal = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("userId");
        if (int.TryParse(claimVal, out var fromClaim) && fromClaim > 0) return fromClaim;

        if (Request.Headers.TryGetValue("X-User-Id", out var hVal) &&
            int.TryParse(hVal.FirstOrDefault(), out var fromHeader) && fromHeader > 0) return fromHeader;

        return explicitId;
    }
}
